using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    public enum DropKind
    {
        Coin,
        Heart,
        Diamond,
        Chest
    }

    public sealed class DropItem : MonoBehaviour
    {
        public DropKind Kind { get; set; } = DropKind.Coin;
        public int Value { get; set; } = 1;
        public bool IsMagnetized { get; set; }
    }
}
