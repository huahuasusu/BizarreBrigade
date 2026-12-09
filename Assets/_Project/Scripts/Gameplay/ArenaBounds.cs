using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Single source of truth for playable arena dimensions (48 x 30 world units).
    /// </summary>
    public static class ArenaBounds
    {
        public static readonly Vector2 ArenaSize = new Vector2(48f, 30f);
        public static readonly Vector2 HalfSize = new Vector2(24f, 15f);
        public const float PlayableHalfX = 23f;
        public const float PlayableHalfY = 14f;

        public static Vector3 ClampPlayable(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, -PlayableHalfX, PlayableHalfX);
            pos.y = Mathf.Clamp(pos.y, -PlayableHalfY, PlayableHalfY);
            return pos;
        }
    }
}
