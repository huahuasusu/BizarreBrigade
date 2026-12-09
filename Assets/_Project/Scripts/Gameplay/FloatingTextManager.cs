using System.Collections.Generic;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Lightweight pooled floating combat & feedback text (damage, crits, heals, shop notices).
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
                e.WorldPos.y += dt * 1.4f;
                _entries[i] = e;
            }
        }

        private void OnGUI()
        {
            if (_entries.Count == 0 || Camera.main == null) return;
            if (_normalStyle == null)
            {
                _normalStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }

            Camera cam = Camera.main;
            Color prev = GUI.color;
            for (int i = 0; i < _entries.Count; i++)
            {
                var e = _entries[i];
                Vector3 sp = cam.WorldToScreenPoint(e.WorldPos);
                if (sp.z < 0f) continue;

                float alpha = Mathf.Clamp01(e.Timer / (e.Duration * 0.4f));
                Color c = e.Color;
                c.a = alpha;
                GUI.color = c;

                float guiY = Screen.height - sp.y;
                GUI.Label(new Rect(sp.x - 70, guiY - 18, 140, 36), e.Text, e.IsBig ? _bigStyle : _normalStyle);
            }
            GUI.color = prev;
        }
    }
}
