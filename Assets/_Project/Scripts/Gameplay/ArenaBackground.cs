using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Procedurally builds a tiled dark-grid arena floor, scattered ambient dungeon details,
    /// and visible boundary border for the 48x30 playable arena.
    /// </summary>
    public sealed class ArenaBackground : MonoBehaviour
    {
        [SerializeField] private Vector2 arenaSize = new Vector2(48f, 30f);

        private void Start()
        {
            arenaSize = ArenaBounds.ArenaSize;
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
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point
            };

            Color baseCol = new Color(0.12f, 0.15f, 0.21f, 1f);
            Color gridCol = new Color(0.16f, 0.20f, 0.28f, 1f);
            Color accentCol = new Color(0.14f, 0.17f, 0.24f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isBorder = x < 2 || y < 2;
                    bool isChecker = ((x / 32) + (y / 32)) % 2 == 0;
                    tex.SetPixel(x, y, isBorder ? gridCol : (isChecker ? baseCol : accentCol));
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
            var pebbleTex = new Texture2D(8, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    bool inside = (x >= 1 && x <= 6 && y >= 2 && y <= 5);
                    pebbleTex.SetPixel(x, y, inside ? new Color(1f, 1f, 1f, 0.22f) : Color.clear);
                }
            }
            pebbleTex.Apply();
            Sprite pebbleSpr = Sprite.Create(pebbleTex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 16f);

            for (int i = 0; i < 42; i++)
            {
                var prop = new GameObject($"FloorDetail_{i}");
                prop.transform.SetParent(transform);
                prop.transform.position = new Vector3(
                    Random.Range(-ArenaBounds.PlayableHalfX + 1f, ArenaBounds.PlayableHalfX - 1f),
                    Random.Range(-ArenaBounds.PlayableHalfY + 1f, ArenaBounds.PlayableHalfY - 1f),
                    0f);
                prop.transform.localScale = Vector3.one * Random.Range(0.7f, 1.5f);
                var sr = prop.AddComponent<SpriteRenderer>();
                sr.sprite = pebbleSpr;
                sr.color = i % 3 == 0 ? new Color(0.55f, 0.35f, 0.45f, 0.4f) : new Color(0.35f, 0.45f, 0.60f, 0.35f);
                sr.sortingOrder = -8;
            }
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
            lr.startColor = new Color(0.35f, 0.65f, 0.95f, 0.75f);
            lr.endColor = new Color(0.35f, 0.65f, 0.95f, 0.75f);

            float hx = arenaSize.x * 0.5f;
            float hy = arenaSize.y * 0.5f;
            lr.SetPosition(0, new Vector3(-hx, -hy, 0f));
            lr.SetPosition(1, new Vector3(hx, -hy, 0f));
            lr.SetPosition(2, new Vector3(hx, hy, 0f));
            lr.SetPosition(3, new Vector3(-hx, hy, 0f));
        }
    }
}
