using System.Collections.Generic;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Lightweight pooled floating combat & feedback text (damage, crits, heals, shop notices)
    /// rendered with crisp OS dynamic typography, punchy scale pop-in, and dark outline.
    /// </summary>
    public sealed class FloatingTextManager : MonoBehaviour
    {
        public static FloatingTextManager Instance { get; private set; }

        private struct FloatingEntry
        {
            public Vector3 WorldPos;
            public string Text;
            public Color Color;
            public float Timer;
            public float Duration;
            public bool IsBig;
        }

        private readonly List<FloatingEntry> _entries = new List<FloatingEntry>(64);
        private GUIStyle _normalStyle;
        private GUIStyle _bigStyle;

        private void Awake()
        {
            Instance = this;
        }

        public void SpawnText(Vector3 worldPos, string text, Color color, bool isBig = false, float duration = 0.65f)
        {
            if (_entries.Count > 64) _entries.RemoveAt(0);
            _entries.Add(new FloatingEntry
            {
                WorldPos = worldPos + new Vector3(Random.Range(-0.25f, 0.25f), 0.35f, 0f),
                Text = text,
                Color = color,
                Timer = duration,
                Duration = duration,
                IsBig = isBig
            });
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var e = _entries[i];
                e.Timer -= dt;
                if (e.Timer <= 0f)
                {
                    _entries.RemoveAt(i);
                    continue;
                }
                e.WorldPos.y += dt * 1.45f;
                _entries[i] = e;
            }
        }

        private void OnGUI()
        {
            if (_entries.Count == 0 || Camera.main == null) return;
            var theme = ProceduralUITheme.Instance;
            if (_normalStyle == null)
            {
                _normalStyle = new GUIStyle
                {
                    font = theme.UIFont,
                    fontSize = 19,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _bigStyle = new GUIStyle
                {
                    font = theme.UIFont,
                    fontSize = 25,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }

            Camera cam = Camera.main;
            Matrix4x4 prevMatrix = GUI.matrix;

            for (int i = 0; i < _entries.Count; i++)
            {
                var e = _entries[i];
                Vector3 sp = cam.WorldToScreenPoint(e.WorldPos);
                if (sp.z < 0f) continue;

                float elapsed = e.Duration - e.Timer;
                float popScale = elapsed < 0.10f
                    ? Mathf.Lerp(1.38f, 1.0f, elapsed / 0.10f)
                    : 1.0f;
                float alpha = Mathf.Clamp01(e.Timer / (e.Duration * 0.38f));

                Color fill = e.Color;
                fill.a = alpha;
                Color outline = new Color(0.03f, 0.04f, 0.08f, alpha * 0.96f);

                float guiX = sp.x;
                float guiY = Screen.height - sp.y;

                Vector2 pivot = new Vector2(guiX, guiY);
                GUI.matrix = Matrix4x4.TRS(pivot, Quaternion.identity, new Vector3(popScale, popScale, 1f))
                           * Matrix4x4.Translate(-pivot);

                Rect labelRect = new Rect(guiX - 90f, guiY - 22f, 180f, 44f);
                ProceduralUITheme.DrawOutlinedText(labelRect, e.Text, e.IsBig ? _bigStyle : _normalStyle, fill, outline, e.IsBig ? 1.8f : 1.4f);
            }

            GUI.matrix = prevMatrix;
        }
    }
}
