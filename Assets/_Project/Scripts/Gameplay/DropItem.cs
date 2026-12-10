using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    public enum DropKind
    {
        Coin,
        Heart,
        Diamond,
        Chest,
        CustomCurrency
    }

    public sealed class DropItem : MonoBehaviour
    {
        public DropKind Kind { get; set; } = DropKind.Coin;
        public string CurrencyId { get; set; } = "gold";
        public int Value { get; set; } = 1;
        public bool IsMagnetized { get; set; }
    }
}
