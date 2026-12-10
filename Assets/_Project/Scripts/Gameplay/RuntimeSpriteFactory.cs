using System.Collections.Generic;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    public enum PixelSpriteKind
    {
        Hero,
        HeroDaiDai,
        HeroCardKing,
        HeroThunder,
        EnemySlime,
        EnemyCharger,
        EnemyShooter,
        EnemyBomber,
        EnemyShieldElite,
        EnemyBoss,
        CompJungle,
        CompFox,
        CompTV,
        Crate,
        Coin,
        SlashArc,
        ShopkeeperOctopus,
        RerollButton,
        NextPortal,
        ItemGlove,
        ItemCollar,
        ItemQuill,
        ItemBadge,
        ItemClover,
        SpawnWarning,
        PlayerOrb,
        EnemyOrb,
        Heart,
        Diamond,
        Chest,
        CompShadow,
        BlackMarketOctopus,
        ItemDemonPact,
        ItemChalice,
        CompBull,
        CompShaman,
        CompSnowman,
        CompPenguin,
        CompCat,
        CompAbyssEye,
        ItemSpikeArmor,
        ItemBoots,
        ItemPrism,
        ItemGoggles,
        ItemHorn,
        ItemGoldTooth
    }

    /// <summary>
    /// Generates crisp, zero-dependency CC0 pixel-art sprites with transparent backgrounds
    /// for every character, companion, item, shop prop, projectile, and VFX.
    /// </summary>
    public static class RuntimeSpriteFactory
    {
        private static readonly Dictionary<PixelSpriteKind, Sprite> Cache = new Dictionary<PixelSpriteKind, Sprite>();
        private static readonly Dictionary<PixelSpriteKind, Texture2D> PortraitCache = new Dictionary<PixelSpriteKind, Texture2D>();

        public static Texture2D GetPortraitTexture(PixelSpriteKind kind)
        {
            if (PortraitCache.TryGetValue(kind, out Texture2D cached) && cached != null) return cached;

            string resourcePath = kind switch
            {
                PixelSpriteKind.Hero => "Sprites/Heroes/Hero_AGong_Portrait",
                PixelSpriteKind.HeroDaiDai => "Sprites/Heroes/Hero_DaiDai_Portrait",
                PixelSpriteKind.HeroCardKing => "Sprites/Heroes/Hero_CardKing_Portrait",
                PixelSpriteKind.HeroThunder => "Sprites/Heroes/Hero_ThunderRanger_Portrait",
                _ => null
            };

            if (!string.IsNullOrEmpty(resourcePath))
            {
                Texture2D loaded = Resources.Load<Texture2D>(resourcePath);
                if (loaded != null)
                {
                    loaded.filterMode = FilterMode.Bilinear;
                    PortraitCache[kind] = loaded;
                    return loaded;
                }
            }

            Texture2D fallback = GetPixelSprite(kind)?.texture;
            if (fallback != null) PortraitCache[kind] = fallback;
            return fallback;
        }

        public static Sprite CreateCircleSprite(int size, Color color)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            float r = size * 0.45f;
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center);
                    Color c = dist <= r ? new Color(color.r, color.g, color.b, color.a * Mathf.Clamp01(r - dist)) : Color.clear;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        }

        public static Sprite GetPixelSprite(PixelSpriteKind kind)
        {
            if (Cache.TryGetValue(kind, out Sprite cached) && cached != null) return cached;

            string heroResource = kind switch
            {
                PixelSpriteKind.Hero => "Sprites/Heroes/Hero_AGong",
                PixelSpriteKind.HeroDaiDai => "Sprites/Heroes/Hero_DaiDai",
                PixelSpriteKind.HeroCardKing => "Sprites/Heroes/Hero_CardKing",
                PixelSpriteKind.HeroThunder => "Sprites/Heroes/Hero_ThunderRanger",
                _ => null
            };
            if (!string.IsNullOrEmpty(heroResource))
            {
                Texture2D heroTex = Resources.Load<Texture2D>(heroResource);
                if (heroTex != null)
                {
                    heroTex.filterMode = FilterMode.Bilinear;
                    Sprite custom = Sprite.Create(heroTex, new Rect(0, 0, heroTex.width, heroTex.height), new Vector2(0.5f, 0.5f), 205f);
                    Cache[kind] = custom;
                    return custom;
                }
            }

            Sprite created = BuildPixelSprite(kind);
            Cache[kind] = created;
            return created;
        }

        public static bool DoesHeroSpriteFaceLeft(PixelSpriteKind kind)
        {
            string heroResource = kind switch
            {
                PixelSpriteKind.Hero => "Sprites/Heroes/Hero_AGong",
                PixelSpriteKind.HeroDaiDai => "Sprites/Heroes/Hero_DaiDai",
                PixelSpriteKind.HeroCardKing => "Sprites/Heroes/Hero_CardKing",
                PixelSpriteKind.HeroThunder => "Sprites/Heroes/Hero_ThunderRanger",
                _ => null
            };
            return !string.IsNullOrEmpty(heroResource) && Resources.Load<Texture2D>(heroResource) != null;
        }

        private static Sprite BuildPixelSprite(PixelSpriteKind kind)
        {
            return kind switch
            {
                PixelSpriteKind.Hero => FromPattern(new[]
                {
                    "....WWWWWWWW....",
                    "..WWWWWWWWWWWW..",
                    ".WWWWWWWWWWWWWW.",
                    ".WWSSSSSSSSSSWW.",
                    "..SSOOOOOOOOSS..",
                    "..SOOSSSSSSSOOS.",
                    "..SOKSSSSSSSKOS.",
                    "..SOOOOOOOOOOOS.",
                    "...SSSPPPPSSSS..",
                    "...SSSSSSSSSS...",
                    "...BBBWWWWBBB...",
                    "..BBBBWWWWBBBB..",
                    "..BBBBBBBBBBBB..",
                    "....BB....BB...."
                }, new Dictionary<char, Color>
                {
                    ['W'] = new Color(0.97f, 0.94f, 0.88f), // fluffy cream-white hair
                    ['S'] = new Color(0.99f, 0.84f, 0.72f), // warm face
                    ['O'] = new Color(0.76f, 0.42f, 0.22f), // round glasses frame
                    ['K'] = new Color(0.14f, 0.12f, 0.16f), // dot eyes
                    ['P'] = new Color(0.95f, 0.56f, 0.54f), // smile / blush
                    ['B'] = new Color(0.28f, 0.52f, 0.82f)  // overalls
                }, 16f),

                PixelSpriteKind.HeroDaiDai => FromPattern(new[]
                {
                    "......WWWW......",
                    ".....WWWWWW.....",
                    "......YYYY......",
                    "...WWWWWWWWWW...",
                    "..WWWWWWWWWWWW..",
                    ".WWWWWWWWWWWWWW.",
                    ".WWWWWWWWWWWWWW.",
                    ".WWKKWWWWWWKKWW.",
                    ".WWWWWWKKWWWWWW.",
                    ".WWWWWKKKKWWWWW.",
                    ".WWWWWWWWWWWWWW.",
                    "..WWWWWWWWWWWW..",
                    "...WWWWWWWWWW..."
                }, new Dictionary<char, Color>
                {
                    ['W'] = new Color(0.96f, 0.96f, 0.97f), // plump coin pouch
                    ['Y'] = new Color(0.95f, 0.76f, 0.22f), // golden tie string
                    ['K'] = new Color(0.16f, 0.16f, 0.20f)  // cute minimal symbol face
                }, 15f),

                PixelSpriteKind.HeroCardKing => FromPattern(new[]
                {
                    "..YY..YYYY..YY..",
                    "..YYYYRYYYRYTY..",
                    "..YYYYYYYYYYYY..",
                    "...WWWWWWWWWW...",
                    "..WWBBWWWWBBWW..",
                    "..WWWWWWWWWWWW..",
                    "..WWWRRRRRRWWW..",
                    "..BBBBBRRBBBBB..",
                    ".BBBBBYYYYBBBBB.",
                    ".RRRRRRRRRRRRRR.",
                    "..BBBBBBBBBBBB..",
                    "....BB....BB...."
                }, new Dictionary<char, Color>
                {
                    ['Y'] = new Color(1f, 0.80f, 0.20f),
                    ['T'] = new Color(1f, 0.92f, 0.45f),
                    ['W'] = new Color(0.96f, 0.96f, 0.98f),
                    ['B'] = new Color(0.20f, 0.34f, 0.74f),
                    ['R'] = new Color(0.88f, 0.20f, 0.28f)
                }, 15f),

                PixelSpriteKind.HeroThunder => FromPattern(new[]
                {
                    "......YY........",
                    ".....YYY........",
                    "....YYYY........",
                    "...PPPPPPPPPP...",
                    "..PPPPPPPPPPPP..",
                    "..PPYYPPPPYYPP..",
                    "..PPYYPPPPYYPP..",
                    "..PPPPPPPPPPPP..",
                    "..PPPPPYYPPPPP..",
                    "..PPPPPPPPPPPP..",
                    "...PPPPPPPPPP...",
                    "....PP....PP...."
                }, new Dictionary<char, Color>
                {
                    ['P'] = new Color(0.76f, 0.32f, 0.96f), // quirky purple ZiZi-style blob
                    ['Y'] = new Color(1.00f, 0.88f, 0.24f)  // bright yellow spark eyes & horn
                }, 15f),

                PixelSpriteKind.EnemySlime => FromPattern(new[]
                {
                    "....KKKKKKKK....",
                    "..KKKKKKKKKKKK..",
                    ".KKKKKKKKKKKKKK.",
                    ".KKKKKKKKKKKKKK.",
                    ".KKKKWWWWWWKKKK.",
                    ".KKKKWWRRWWKKKK.",
                    ".KKKKWWRRWWKKKK.",
                    ".KKKKWWWWWWKKKK.",
                    ".KKKKKKKKKKKKKK.",
                    ".KKKKKKKKKKKKKK.",
                    "..KK..KKKK..KK.."
                }, new Dictionary<char, Color>
                {
                    ['K'] = new Color(0.12f, 0.12f, 0.16f),
                    ['W'] = Color.white,
                    ['R'] = new Color(0.95f, 0.18f, 0.22f)
                }, 14f),

                PixelSpriteKind.EnemyBoss => FromPattern(new[]
                {
                    ".......GG.......",
                    "......GGGG......",
                    ".......KK.......",
                    "...KKKKKKKKKK...",
                    "..KKKKKKKKKKKK..",
                    ".KKKKKKKKKKKKKK.",
                    ".KKWWKKKKKKWWKK.",
                    ".KKWRKKKKKKRWKK.",
                    ".KKWWKKKKKKWWKK.",
                    ".KKKKRRRRRRKKKK.",
                    ".KKKKKKKKKKKKKK.",
                    ".KK.KK.KK.KK.KK."
                }, new Dictionary<char, Color>
                {
                    ['G'] = new Color(0.3f, 0.95f, 0.4f),
                    ['K'] = new Color(0.10f, 0.08f, 0.14f),
                    ['W'] = Color.white,
                    ['R'] = new Color(1f, 0.18f, 0.25f)
                }, 12f),

                PixelSpriteKind.CompJungle => FromPattern(new[]
                {
                    "...OOOOOOOOOO...",
                    "..OOOOOOOOOOOO..",
                    "..OOSSSSSSSSOO..",
                    "..OOSBSSSSBSOO..",
                    "..OOSSSSSSSSOO..",
                    "...SSSSSSSSSS...",
                    "..BBBBBBBBBBBB..",
                    "..BBBBBBBBBBBB..",
                    "...BB..BB..BB..."
                }, new Dictionary<char, Color>
                {
                    ['O'] = new Color(0.92f, 0.42f, 0.16f),
                    ['S'] = new Color(0.98f, 0.78f, 0.62f),
                    ['B'] = new Color(0.38f, 0.24f, 0.14f)
                }, 16f),

                PixelSpriteKind.CompFox => FromPattern(new[]
                {
                    "..PP........PP..",
                    "..PPP......PPP..",
                    "..PPPPPPPPPPPP..",
                    "..PPPPPPPPPPPP..",
                    "..PPBPPPPPPBPP..",
                    "..PPPPPPPPPPPP..",
                    "...PPPPWWPPPP...",
                    "...PPPPPPPPPP...",
                    "....PP....PP...."
                }, new Dictionary<char, Color>
                {
                    ['P'] = new Color(0.68f, 0.38f, 0.95f),
                    ['B'] = new Color(0.15f, 0.1f, 0.25f),
                    ['W'] = new Color(0.95f, 0.85f, 1f)
                }, 16f),

                PixelSpriteKind.CompTV => FromPattern(new[]
                {
                    "..CC........CC..",
                    "....CC....CC....",
                    ".TTTTTTTTTTTTTT.",
                    ".TSSSSSSSSSSSST.",
                    ".TSBBSSSSSSBBSST",
                    ".TSSSSSSSSSSSST.",
                    ".TSSGGGGGGGGSST.",
                    ".TTTTTTTTTTTTTT.",
                    "...TT......TT..."
                }, new Dictionary<char, Color>
                {
                    ['C'] = new Color(0.25f, 0.85f, 0.85f),
                    ['T'] = new Color(0.28f, 0.36f, 0.44f),
                    ['S'] = new Color(0.14f, 0.22f, 0.26f),
                    ['B'] = new Color(0.4f, 0.95f, 0.9f),
                    ['G'] = new Color(0.35f, 0.9f, 0.55f)
                }, 16f),

                PixelSpriteKind.Crate => FromPattern(new[]
                {
                    "BBBBBBBBBBBB",
                    "BDDDDDDDDDDB",
                    "BDLLLLLLLLDB",
                    "BDLBBLLBBLDB",
                    "BDLLLLLLLLDB",
                    "BDDDDDDDDDDB",
                    "BDLLLLLLLLDB",
                    "BDDDDDDDDDDB",
                    "BBBBBBBBBBBB"
                }, new Dictionary<char, Color>
                {
                    ['B'] = new Color(0.32f, 0.18f, 0.08f),
                    ['D'] = new Color(0.55f, 0.34f, 0.16f),
                    ['L'] = new Color(0.72f, 0.48f, 0.24f)
                }, 12f),

                PixelSpriteKind.Coin => FromPattern(new[]
                {
                    "..YYYY..",
                    ".YYYYYY.",
                    "YYWWWWYY",
                    "YYWYYWYY",
                    "YYWYYWYY",
                    "YYWWWWYY",
                    ".YYYYYY.",
                    "..YYYY.."
                }, new Dictionary<char, Color>
                {
                    ['Y'] = new Color(1f, 0.82f, 0.12f),
                    ['W'] = new Color(1f, 0.96f, 0.65f)
                }, 16f),

                PixelSpriteKind.SlashArc => FromPattern(new[]
                {
                    "....WWWWWW......",
                    "..WWWWWWWWWW....",
                    ".WWWWW..WWWWW...",
                    "WWWW......WWWW..",
                    "WWW........WWW..",
                    "WW..........WW.."
                }, new Dictionary<char, Color>
                {
                    ['W'] = new Color(1f, 0.82f, 0.35f, 0.92f)
                }, 12f),

                PixelSpriteKind.ShopkeeperOctopus => FromPattern(new[]
                {
                    "......RRRRRR......",
                    "....RRRRRRRRRR....",
                    "....RRYYRRYYRR....",
                    "...OOOOOOOOOOOO...",
                    "..OOOOOOOOOOOOOO..",
                    "..OOWWOOOOOOWWOO..",
                    "..OOWKOOOOOOWKOO..",
                    "..OOOOOOOOOOOOOO..",
                    "...OOSSSSSSSSOO...",
                    "..OOOOOOOOOOOOOO..",
                    ".OOO..OOOOOO..OOO.",
                    "OOO...OO..OO...OOO",
                    "OO....OO..OO....OO"
                }, new Dictionary<char, Color>
                {
                    ['R'] = new Color(0.88f, 0.20f, 0.22f),
                    ['Y'] = new Color(0.98f, 0.82f, 0.28f),
                    ['O'] = new Color(0.94f, 0.56f, 0.18f),
                    ['W'] = Color.white,
                    ['K'] = new Color(0.12f, 0.10f, 0.14f),
                    ['S'] = new Color(0.98f, 0.86f, 0.72f)
                }, 4.5f),

                PixelSpriteKind.RerollButton => FromPattern(new[]
                {
                    "..BBBBBBBBBB..",
                    ".BCCCCCCCCCCB.",
                    "BCCCCCCCCCCCCB",
                    "BCCWWWWWWWWCCB",
                    "BCCWW....WWCCB",
                    "BCCWW...WWWWCB",
                    "BCCWW........B",
                    "BCCWWWW....WWB",
                    "BCCWWWWWWWWCCB",
                    "BCCCCCCCCCCCCB",
                    ".BCCCCCCCCCCB.",
                    "..BBBBBBBBBB.."
                }, new Dictionary<char, Color>
                {
                    ['B'] = new Color(0.14f, 0.22f, 0.34f),
                    ['C'] = new Color(0.24f, 0.62f, 0.90f),
                    ['W'] = Color.white
                }, 12f),

                PixelSpriteKind.NextPortal => FromPattern(new[]
                {
                    "...GGGGGGGG...",
                    "..GLLLLLLLLG..",
                    ".GLLLLLLLLLLG.",
                    "GLLLLWWLLLLLLG",
                    "GLLLLLWWLLLLLG",
                    "GLLWWWWWWWWLLG",
                    "GLLWWWWWWWWLLG",
                    "GLLLLLWWLLLLLG",
                    "GLLLLWWLLLLLLG",
                    ".GLLLLLLLLLLG.",
                    "..GLLLLLLLLG..",
                    "...GGGGGGGG..."
                }, new Dictionary<char, Color>
                {
                    ['G'] = new Color(0.20f, 0.55f, 0.38f),
                    ['L'] = new Color(0.32f, 0.82f, 0.54f),
                    ['W'] = Color.white
                }, 8f),

                PixelSpriteKind.ItemGlove => FromPattern(new[]
                {
                    "...RRRRRR...",
                    "..RRRRRRRR..",
                    ".RRRRRRRRRR.",
                    ".RRRRRRRRRR.",
                    ".RRRRRRRRRR.",
                    "..RRRRRRRR..",
                    "..WWWWWWWW..",
                    "..WWWWWWWW.."
                }, new Dictionary<char, Color>
                {
                    ['R'] = new Color(0.92f, 0.28f, 0.35f),
                    ['W'] = new Color(0.96f, 0.96f, 0.98f)
                }, 14f),

                PixelSpriteKind.ItemCollar => FromPattern(new[]
                {
                    "..BBBBBBBB..",
                    ".BSSSSSSSSB.",
                    "BSS......SSB",
                    "BS........SB",
                    "BSS......SSB",
                    ".BSSSSSSSSB.",
                    "..BBYYYYBB..",
                    "....YYYY...."
                }, new Dictionary<char, Color>
                {
                    ['B'] = new Color(0.25f, 0.35f, 0.52f),
                    ['S'] = new Color(0.62f, 0.78f, 0.96f),
                    ['Y'] = new Color(0.98f, 0.82f, 0.22f)
                }, 14f),

                PixelSpriteKind.ItemQuill => FromPattern(new[]
                {
                    "......YYYY..",
                    ".....YYYYYY.",
                    "....YYYYYYY.",
                    "...YYYYYYY..",
                    "..YYYYYYY...",
                    ".WWYYYY.....",
                    "WW..........",
                    "W..........."
                }, new Dictionary<char, Color>
                {
                    ['Y'] = new Color(0.98f, 0.84f, 0.26f),
                    ['W'] = new Color(0.95f, 0.95f, 0.98f)
                }, 14f),

                PixelSpriteKind.ItemBadge => FromPattern(new[]
                {
                    "..RRRRRRRR..",
                    ".RRRRYYRRRR.",
                    "RRRYYYYYYRRR",
                    "RRYYYYYYYYRR",
                    "RRRYYYYYYRRR",
                    ".RRRRYYRRRR.",
                    "..RRRRRRRR..",
                    "...RR..RR..."
                }, new Dictionary<char, Color>
                {
                    ['R'] = new Color(0.88f, 0.20f, 0.24f),
                    ['Y'] = new Color(1f, 0.86f, 0.24f)
                }, 14f),

                PixelSpriteKind.ItemClover => FromPattern(new[]
                {
                    "..GG....GG..",
                    ".GGGG..GGGG.",
                    "..GGGGGGGG..",
                    "GGGGGGGGGGGG",
                    ".GGGGGGGGGG.",
                    "..GGGGGGGG..",
                    "....GGGG....",
                    "....GG......"
                }, new Dictionary<char, Color>
                {
                    ['G'] = new Color(0.26f, 0.88f, 0.40f)
                }, 14f),

                PixelSpriteKind.SpawnWarning => FromPattern(new[]
                {
                    "RR........RR",
                    "RRR......RRR",
                    ".RRR....RRR.",
                    "..RRR..RRR..",
                    "...RRRRRR...",
                    "....RRRR....",
                    "...RRRRRR...",
                    "..RRR..RRR..",
                    ".RRR....RRR.",
                    "RRR......RRR",
                    "RR........RR"
                }, new Dictionary<char, Color>
                {
                    ['R'] = new Color(1f, 0.22f, 0.24f, 0.78f)
                }, 14f),

                PixelSpriteKind.PlayerOrb => FromPattern(new[]
                {
                    "..PPPP..",
                    ".PWWWWP.",
                    "PWWWWWWP",
                    "PWWWWWWP",
                    ".PWWWWP.",
                    "..PPPP.."
                }, new Dictionary<char, Color>
                {
                    ['P'] = new Color(0.75f, 0.55f, 1f),
                    ['W'] = new Color(1f, 0.95f, 0.72f)
                }, 16f),

                PixelSpriteKind.EnemyOrb => FromPattern(new[]
                {
                    "..RRRR..",
                    ".RRRRRR.",
                    "RRWWWWWR",
                    "RRWWWWWR",
                    ".RRRRRR.",
                    "..RRRR.."
                }, new Dictionary<char, Color>
                {
                    ['R'] = new Color(1f, 0.16f, 0.22f),
                    ['W'] = new Color(1f, 0.78f, 0.78f)
                }, 14f),

                PixelSpriteKind.Heart => FromPattern(new[]
                {
                    ".RRR..RRR.",
                    "RRRRRRRRRR",
                    "RRWRRRRRRR",
                    "RRRRRRRRRR",
                    ".RRRRRRRR.",
                    "..RRRRRR..",
                    "...RRRR...",
                    "....RR...."
                }, new Dictionary<char, Color>
                {
                    ['R'] = new Color(0.96f, 0.22f, 0.34f),
                    ['W'] = new Color(1f, 0.80f, 0.85f)
                }, 14f),

                PixelSpriteKind.Diamond => FromPattern(new[]
                {
                    "....CC....",
                    "...CCCC...",
                    "..CCWWCC..",
                    ".CCWWWWCC.",
                    "CCWWWWWWCC",
                    ".CCCCCCCC.",
                    "..CCCCCC..",
                    "...CCCC...",
                    "....CC...."
                }, new Dictionary<char, Color>
                {
                    ['C'] = new Color(0.18f, 0.84f, 1f),
                    ['W'] = new Color(0.85f, 0.98f, 1f)
                }, 14f),

                PixelSpriteKind.Chest => FromPattern(new[]
                {
                    ".YYYYYYYYYY.",
                    "YBBBBBBBBBBY",
                    "YBDDDDDDDDBY",
                    "YYYYYYYYYYYY",
                    "YBDDYYYYDDBY",
                    "YBDDYYYYDDBY",
                    "YBDDDDDDDDBY",
                    ".BBBBBBBBBB."
                }, new Dictionary<char, Color>
                {
                    ['Y'] = new Color(1f, 0.84f, 0.20f),
                    ['B'] = new Color(0.36f, 0.20f, 0.08f),
                    ['D'] = new Color(0.66f, 0.40f, 0.18f)
                }, 10f),

                PixelSpriteKind.CompShadow => FromPattern(new[]
                {
                    "...PPPPPP...",
                    "..PPPPPPPP..",
                    ".PPPKKKKPPP.",
                    ".PPKRRRRKPP.",
                    ".PPPKKKKPPP.",
                    "..PPPPPPPP..",
                    "..KKKKKKKK..",
                    "..KKPPPPKK..",
                    "...KK..KK..."
                }, new Dictionary<char, Color>
                {
                    ['P'] = new Color(0.45f, 0.16f, 0.68f),
                    ['K'] = new Color(0.12f, 0.10f, 0.18f),
                    ['R'] = new Color(1f, 0.22f, 0.32f)
                }, 16f),

                PixelSpriteKind.BlackMarketOctopus => FromPattern(new[]
                {
                    "......PPPPPP......",
                    "....PPPPPPPPPP....",
                    "....PPYYPPYYPP....",
                    "...KKKKKKKKKKKK...",
                    "..KKKKKKKKKKKKKK..",
                    "..KKRRKKKKKKRRKK..",
                    "..KKRYKKKKKKRYKK..",
                    "..KKKKKKKKKKKKKK..",
                    "...KKPPPPPPPPKK...",
                    "..KKKKKKKKKKKKKK..",
                    ".KKK..KKKKKK..KKK.",
                    "KKK...KK..KK...KKK",
                    "KK....KK..KK....KK"
                }, new Dictionary<char, Color>
                {
                    ['P'] = new Color(0.55f, 0.18f, 0.78f),
                    ['Y'] = new Color(1f, 0.82f, 0.25f),
                    ['K'] = new Color(0.18f, 0.12f, 0.26f),
                    ['R'] = new Color(1f, 0.22f, 0.32f)
                }, 4.5f),

                PixelSpriteKind.ItemDemonPact => FromPattern(new[]
                {
                    ".PPPPPPPPPP.",
                    "PWWWWWWWWWWP",
                    "PWWWRRRRWWWP",
                    "PWWRWWWWWRWP",
                    "PWWWRRRRWWWP",
                    "PWWWWWWWWWWP",
                    ".PPPPPPPPPP."
                }, new Dictionary<char, Color>
                {
                    ['P'] = new Color(0.48f, 0.14f, 0.58f),
                    ['W'] = new Color(0.94f, 0.88f, 0.78f),
                    ['R'] = new Color(0.92f, 0.16f, 0.24f)
                }, 14f),

                PixelSpriteKind.ItemChalice => FromPattern(new[]
                {
                    "..YYYYYYYY..",
                    ".YRRRRRRRRY.",
                    ".YRRRRRRRRY.",
                    "..YYYYYYYY..",
                    "....YYYY....",
                    "....YYYY....",
                    "..YYYYYYYY.."
                }, new Dictionary<char, Color>
                {
                    ['Y'] = new Color(0.98f, 0.82f, 0.22f),
                    ['R'] = new Color(0.88f, 0.12f, 0.22f)
                }, 14f),

                PixelSpriteKind.CompBull => FromPattern(new[]
                {
                    "WW............WW",
                    ".WW..BBBBBB..WW.",
                    "..WWBBBBBBBBWW..",
                    "...BBBBBBBBBB...",
                    "...BBWBBBBWBB...",
                    "...BBBBBBBBBB...",
                    "....BBRRRRBB....",
                    "...BBBBBBBBBB...",
                    "...BB..BB..BB..."
                }, new Dictionary<char, Color>
                {
                    ['W'] = new Color(0.96f, 0.94f, 0.86f),
                    ['B'] = new Color(0.55f, 0.26f, 0.16f),
                    ['R'] = new Color(0.92f, 0.36f, 0.28f)
                }, 15f),

                PixelSpriteKind.CompShaman => FromPattern(new[]
                {
                    "..GG..YY..GG..",
                    "...GGGGGGGG...",
                    "..BBBBBBBBBB..",
                    "..BBWBBBBWBB..",
                    "..BBBBBBBBBB..",
                    "...TTTTTTTT...",
                    "..TTTTTTTTTT..",
                    "...TT....TT..."
                }, new Dictionary<char, Color>
                {
                    ['G'] = new Color(0.32f, 0.88f, 0.42f),
                    ['Y'] = new Color(0.98f, 0.84f, 0.26f),
                    ['B'] = new Color(0.62f, 0.38f, 0.22f),
                    ['W'] = Color.white,
                    ['T'] = new Color(0.24f, 0.65f, 0.72f)
                }, 15f),

                PixelSpriteKind.CompSnowman => FromPattern(new[]
                {
                    "....BBBBBB....",
                    "...BBBBBBBB...",
                    "..WWWWWWWWWW..",
                    "..WWBWWWWBWW..",
                    "..WWWWWWWWWW..",
                    "...WWOOOOOW...",
                    "..WWWWWWWWWW..",
                    "..WWWWWWWWWW..",
                    "...WWWWWWWW..."
                }, new Dictionary<char, Color>
                {
                    ['B'] = new Color(0.24f, 0.56f, 0.92f),
                    ['W'] = new Color(0.92f, 0.97f, 1f),
                    ['O'] = new Color(0.98f, 0.56f, 0.18f)
                }, 15f),

                PixelSpriteKind.CompPenguin => FromPattern(new[]
                {
                    "....KKKKKK....",
                    "...KKKKKKKK...",
                    "..KKWWWWWWKK..",
                    "..KKBWWWWBKK..",
                    "..KKWWYYWWKK..",
                    "..KKWWWWWWKK..",
                    "..KKWWWWWWKK..",
                    "...KKWWWWKK...",
                    "....YY..YY...."
                }, new Dictionary<char, Color>
                {
                    ['K'] = new Color(0.18f, 0.24f, 0.36f),
                    ['W'] = new Color(0.95f, 0.97f, 1f),
                    ['B'] = new Color(0.10f, 0.12f, 0.18f),
                    ['Y'] = new Color(0.98f, 0.72f, 0.20f)
                }, 15f),

                PixelSpriteKind.CompCat => FromPattern(new[]
                {
                    "..WW......WW..",
                    "..WWW....WWW..",
                    "..WWWWWWWWWW..",
                    "..WWBWWWWBWW..",
                    "..WWWWPPWWWW..",
                    "...WWWWWWWW...",
                    "...WWYYYYWW...",
                    "...WWYYYYWW...",
                    "....WW..WW...."
                }, new Dictionary<char, Color>
                {
                    ['W'] = new Color(0.98f, 0.95f, 0.88f),
                    ['B'] = new Color(0.18f, 0.14f, 0.16f),
                    ['P'] = new Color(0.98f, 0.52f, 0.58f),
                    ['Y'] = new Color(0.98f, 0.82f, 0.20f)
                }, 15f),

                PixelSpriteKind.CompAbyssEye => FromPattern(new[]
                {
                    "....PPPPPP....",
                    "..PPPPPPPPPP..",
                    ".PPPWWWWWWPPP.",
                    ".PPWWWRRWWWPP.",
                    ".PPWWWRRWWWPP.",
                    ".PPPWWWWWWPPP.",
                    "..PPPPPPPPPP..",
                    "....PP..PP...."
                }, new Dictionary<char, Color>
                {
                    ['P'] = new Color(0.42f, 0.14f, 0.65f),
                    ['W'] = new Color(0.96f, 0.90f, 1f),
                    ['R'] = new Color(0.98f, 0.18f, 0.32f)
                }, 14f),

                PixelSpriteKind.ItemSpikeArmor => FromPattern(new[]
                {
                    ".S..SSSSSS..S.",
                    "..SSSSSSSSSS..",
                    "SSSSSSSSSSSSSS",
                    "..SSBBBBBBSS..",
                    "..SSBBBBBBSS..",
                    "...SSBBBBSS...",
                    "....SSSSSS...."
                }, new Dictionary<char, Color>
                {
                    ['S'] = new Color(0.75f, 0.82f, 0.90f),
                    ['B'] = new Color(0.32f, 0.38f, 0.48f)
                }, 14f),

                PixelSpriteKind.ItemBoots => FromPattern(new[]
                {
                    "....BBBBBB....",
                    "....BBBBBB....",
                    "....BYYYYB....",
                    "...BBBBBBB....",
                    "..BBBBBBBBBB..",
                    "..WWWWWWWWWW.."
                }, new Dictionary<char, Color>
                {
                    ['B'] = new Color(0.24f, 0.65f, 0.95f),
                    ['Y'] = new Color(0.98f, 0.85f, 0.25f),
                    ['W'] = Color.white
                }, 14f),

                PixelSpriteKind.ItemPrism => FromPattern(new[]
                {
                    ".....CCCC.....",
                    "....CCWWCC....",
                    "...CCWWWWCC...",
                    "..CCWWPPWWCC..",
                    ".CCWWWWWWWWCC.",
                    "CCCCCCCCCCCCCC"
                }, new Dictionary<char, Color>
                {
                    ['C'] = new Color(0.35f, 0.92f, 1f),
                    ['W'] = new Color(0.95f, 0.98f, 1f),
                    ['P'] = new Color(0.92f, 0.48f, 0.98f)
                }, 14f),

                PixelSpriteKind.ItemGoggles => FromPattern(new[]
                {
                    ".BBBBBBBBBBBB.",
                    "BRRRBBBBBRRRBB",
                    "BRWRBBBBBRWRBB",
                    "BRRRBBBBBRRRBB",
                    ".BBBBBBBBBBBB."
                }, new Dictionary<char, Color>
                {
                    ['B'] = new Color(0.32f, 0.24f, 0.20f),
                    ['R'] = new Color(0.96f, 0.32f, 0.24f),
                    ['W'] = new Color(1f, 0.90f, 0.65f)
                }, 14f),

                PixelSpriteKind.ItemHorn => FromPattern(new[]
                {
                    "..........YYYY",
                    ".......YYYYYYY",
                    "....YYYYYYYYYY",
                    "..YYYYYYYY..YY",
                    "YYYYYY........"
                }, new Dictionary<char, Color>
                {
                    ['Y'] = new Color(0.96f, 0.78f, 0.26f)
                }, 14f),

                PixelSpriteKind.EnemyCharger => FromPattern(new[]
                {
                    "..YY......YY..",
                    "...YY....YY...",
                    "..RRRRRRRRRR..",
                    ".RRRRRRRRRRRR.",
                    "RRRWRRRRRRWRRR",
                    "RRRRRRRRRRRRRR",
                    ".RRRRDDDDDDRR.",
                    "..DD......DD.."
                }, new Dictionary<char, Color>
                {
                    ['R'] = new Color(0.92f, 0.24f, 0.18f),
                    ['D'] = new Color(0.55f, 0.12f, 0.10f),
                    ['Y'] = new Color(1f, 0.85f, 0.28f),
                    ['W'] = Color.white
                }, 14f),

                PixelSpriteKind.EnemyShooter => FromPattern(new[]
                {
                    "...PPPPPPPP...",
                    "..PPPPPPPPPP..",
                    ".PPPWWWWWWPPP.",
                    "PPPWWMMMMWWPPP",
                    "PPPWWMMMMWWPPP",
                    ".PPPWWWWWWPPP.",
                    "..PPPPPPPPPP..",
                    "...PP....PP..."
                }, new Dictionary<char, Color>
                {
                    ['P'] = new Color(0.62f, 0.22f, 0.85f),
                    ['M'] = new Color(1f, 0.25f, 0.65f),
                    ['W'] = Color.white
                }, 14f),

                PixelSpriteKind.EnemyBomber => FromPattern(new[]
                {
                    "......YY......",
                    ".....YOOY.....",
                    "...KKKKKKKK...",
                    "..KKKRRRRKKK..",
                    ".KKRRRRRRRRKK.",
                    ".KKRRWRRWRRKK.",
                    "..KKRRRRRRKK..",
                    "...KKKKKKKK..."
                }, new Dictionary<char, Color>
                {
                    ['K'] = new Color(0.22f, 0.18f, 0.24f),
                    ['R'] = new Color(0.96f, 0.28f, 0.16f),
                    ['O'] = new Color(1f, 0.58f, 0.15f),
                    ['Y'] = new Color(1f, 0.92f, 0.35f),
                    ['W'] = Color.white
                }, 14f),

                PixelSpriteKind.EnemyShieldElite => FromPattern(new[]
                {
                    "...SSSSSSSS...",
                    "..SSBBBBBBSS..",
                    ".SSBBWWWWBBSS.",
                    "SSBBBCCCCBBBSS",
                    "SSBBBCCCCBBBSS",
                    ".SSBBBBBBBBSS.",
                    ".SSDDDDDDDDSS.",
                    "..DD......DD.."
                }, new Dictionary<char, Color>
                {
                    ['S'] = new Color(0.76f, 0.84f, 0.94f),
                    ['B'] = new Color(0.24f, 0.44f, 0.78f),
                    ['C'] = new Color(0.45f, 0.90f, 1f),
                    ['D'] = new Color(0.18f, 0.24f, 0.38f),
                    ['W'] = Color.white
                }, 14f),

                PixelSpriteKind.ItemGoldTooth => FromPattern(new[]
                {
                    "..YYYYYYYY..",
                    ".YYYYWWYYYY.",
                    ".YYYYYYYYYY.",
                    ".YYYYYYYYYY.",
                    "..YYY..YYY..",
                    "..YY....YY.."
                }, new Dictionary<char, Color>
                {
                    ['Y'] = new Color(1f, 0.82f, 0.16f),
                    ['W'] = new Color(1f, 0.98f, 0.75f)
                }, 14f),

                _ => CreateCircleSprite(32, Color.white)
            };
        }

        private static Sprite FromPattern(string[] rows, Dictionary<char, Color> palette, float ppu)
        {
            int h = rows.Length;
            int w = rows[0].Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };

            for (int y = 0; y < h; y++)
            {
                string row = rows[h - 1 - y];
                for (int x = 0; x < w; x++)
                {
                    char ch = x < row.Length ? row[x] : '.';
                    tex.SetPixel(x, y, palette.TryGetValue(ch, out Color c) ? c : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
        }
    }
}
