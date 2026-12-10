using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Procedurally builds a calm, muted teal-slate stepped dungeon floor (#28465C),
    /// subtle rounded grass tufts & dungeon pebbles matching Bizarre Brigade's readability,
    /// and a soft arena boundary border.
    /// </summary>
    public sealed class ArenaBackground : MonoBehaviour
    {
        [SerializeField] private Vector2 arenaSize = new Vector2(48f, 30f);

        private void Start()
        {
            arenaSize = ArenaBounds.ArenaSize;
            if (Camera.main != null)
            {
                Camera.main.backgroundColor = new Color(0.137f, 0.243f, 0.322f, 1f);
            }
            if (GetComponent<SpriteRenderer>() == null)
            {
                BuildFloor();
            }
            if (GetComponent<LineRenderer>() == null)
            {
                BuildBorder();
            }
            BuildAmbientProps();
        }

        private void BuildFloor()
        {
            const int size = 256;
            const int tile = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            Color baseCol = new Color(0.157f, 0.275f, 0.361f, 1f);  // #28465C
            Color patchCol = new Color(0.200f, 0.341f, 0.443f, 1f); // #335771
            Color deepCol = new Color(0.137f, 0.243f, 0.322f, 1f);  // #233E52

            // Organic stepped patches across an 8x8 coarse grid (tileable!)
            int[,] layout =
            {
                { 0, 0, 1, 1, 0, 0, 0, 2 },
                { 0, 1, 1, 1, 1, 0, 2, 2 },
                { 0, 0, 1, 1, 0, 0, 0, 0 },
                { 2, 0, 0, 0, 0, 1, 1, 0 },
                { 2, 2, 0, 0, 1, 1, 1, 0 },
                { 0, 0, 0, 0, 0, 1, 0, 0 },
                { 0, 1, 1, 0, 0, 0, 0, 2 },
                { 0, 1, 0, 0, 2, 2, 0, 0 }
            };

            for (int y = 0; y < size; y++)
            {
                int gy = (y / tile) % 8;
                int ly = y % tile;
                for (int x = 0; x < size; x++)
                {
                    int gx = (x / tile) % 8;
                    int lx = x % tile;
                    int code = layout[gy, gx];

                    // Soft rounded bevel at patch transitions for smooth lineless vector look
                    if (code != 0)
                    {
                        int leftCode = layout[gy, (gx + 7) % 8];
                        int rightCode = layout[gy, (gx + 1) % 8];
                        int downCode = layout[(gy + 7) % 8, gx];
                        int upCode = layout[(gy + 1) % 8, gx];

                        int edgeX = (lx < 5 && leftCode != code) ? 5 - lx : ((lx >= tile - 5 && rightCode != code) ? lx - (tile - 6) : 0);
                        int edgeY = (ly < 5 && downCode != code) ? 5 - ly : ((ly >= tile - 5 && upCode != code) ? ly - (tile - 6) : 0);
                        if (edgeX > 0 && edgeY > 0 && (edgeX * edgeX + edgeY * edgeY > 25))
                        {
                            code = 0;
                        }
                    }

                    tex.SetPixel(x, y, code == 1 ? patchCol : (code == 2 ? deepCol : baseCol));
                }
            }
            tex.Apply();

            var sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = arenaSize;
            sr.sortingOrder = -10;
        }

        private void BuildAmbientProps()
        {
            Sprite pebbleSpr = CreatePebbleSprite();
            Sprite grassSpr = CreateGrassTuftSprite();

            for (int i = 0; i < 48; i++)
            {
                var prop = new GameObject($"FloorDetail_{i}");
                prop.transform.SetParent(transform);
                prop.transform.position = new Vector3(
                    Random.Range(-ArenaBounds.PlayableHalfX + 1f, ArenaBounds.PlayableHalfX - 1f),
                    Random.Range(-ArenaBounds.PlayableHalfY + 1f, ArenaBounds.PlayableHalfY - 1f),
                    0f);
                prop.transform.localScale = Vector3.one * Random.Range(0.75f, 1.25f);
                var sr = prop.AddComponent<SpriteRenderer>();
                bool isPebble = i % 3 == 0;
                sr.sprite = isPebble ? pebbleSpr : grassSpr;
                sr.color = isPebble ? new Color(0.88f, 0.92f, 0.96f, 0.72f) : new Color(0.11f, 0.21f, 0.29f, 0.65f);
                sr.sortingOrder = -8;
            }
        }

        private static Sprite CreatePebbleSprite()
        {
            const int w = 24, h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            Color stone = new Color(0.36f, 0.46f, 0.54f, 1f);
            Color baseRim = new Color(0.14f, 0.23f, 0.30f, 1f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - 10f) / 7f;
                    float ny = (y - 4f) / 7f;
                    bool mainRock = y >= 4 && (nx * nx + ny * ny <= 1f);
                    float sx = (x - 17f) / 3.5f;
                    float sy = (y - 4f) / 3.5f;
                    bool smallRock = y >= 4 && (sx * sx + sy * sy <= 1f);

                    if (y == 3 && ((x >= 4 && x <= 16) || (x >= 14 && x <= 20))) tex.SetPixel(x, y, baseRim);
                    else if (mainRock || smallRock) tex.SetPixel(x, y, stone);
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 40f);
        }

        private static Sprite CreateGrassTuftSprite()
        {
            const int w = 20, h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dy = y / 12f;
                    bool leftBlade = Mathf.Abs((x - (9.5f - dy * 5f))) < 1.5f && y >= 2 && y <= 13;
                    bool rightBlade = Mathf.Abs((x - (10.5f + dy * 5f))) < 1.5f && y >= 2 && y <= 13;
                    bool midBlade = Mathf.Abs(x - 10f) < 1.2f && y >= 2 && y <= 11;
                    tex.SetPixel(x, y, (leftBlade || rightBlade || midBlade) ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 38f);
        }

        private void BuildBorder()
        {
            var lr = gameObject.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = 4;
            lr.startWidth = 0.16f;
            lr.endWidth = 0.16f;
            lr.sortingOrder = -5;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = new Color(0.32f, 0.58f, 0.80f, 0.65f);
            lr.endColor = new Color(0.32f, 0.58f, 0.80f, 0.65f);

            float hx = arenaSize.x * 0.5f;
            float hy = arenaSize.y * 0.5f;
            lr.SetPosition(0, new Vector3(-hx, -hy, 0f));
            lr.SetPosition(1, new Vector3(hx, -hy, 0f));
            lr.SetPosition(2, new Vector3(hx, hy, 0f));
            lr.SetPosition(3, new Vector3(-hx, hy, 0f));
        }
    }
}
