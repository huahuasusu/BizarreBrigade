using System.Collections.Generic;
using BizarreBrigade.Core;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    public sealed class ProjectileAgent : MonoBehaviour
    {
        public Vector2 Direction { get; private set; }
        public float Speed { get; private set; } = 14f;
        public float RawDamage { get; private set; }
        public float CritRate { get; private set; }
        public float CritDamage { get; private set; }
        public int RemainingPierce { get; private set; }
        public bool AppliesSlow { get; private set; }
        public ElementType Element { get; private set; } = ElementType.Physical;
        public float AnomalyBuildup { get; private set; }
        public float AnomalyProficiency { get; private set; }
        public float LifeTimer { get; set; }

        private readonly HashSet<int> _hitIds = new HashSet<int>();

        public void ResetState(
            Vector2 dir,
            float rawDmg,
            float critRate,
            float critDmg,
            int pierce,
            bool appliesSlow = false,
            float lifetime = 2.5f,
            float speed = 14f,
            ElementType element = ElementType.Physical,
            float anomalyBuildup = 0f,
            float anomalyProficiency = 0f)
        {
            Direction = dir.normalized;
            Speed = speed;
            RawDamage = rawDmg;
            CritRate = critRate;
            CritDamage = critDmg;
            RemainingPierce = pierce;
            AppliesSlow = appliesSlow;
            Element = element;
            AnomalyBuildup = anomalyBuildup;
            AnomalyProficiency = anomalyProficiency;
            LifeTimer = lifetime;
            _hitIds.Clear();
        }

        public bool CanHit(int instanceId) => _hitIds.Add(instanceId);
        public void ConsumePierce() => RemainingPierce--;
    }
}
