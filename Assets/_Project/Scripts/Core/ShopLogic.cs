using System;
using System.Collections.Generic;
using UnityEngine;

namespace BizarreBrigade.Core
{
    public enum CurrencyType
    {
        Gold,
        Diamond,
        CurrentHP,
        MaxHP,
        Custom
    }

    public enum ShopPurchaseResult
    {
        Success,
        InvalidSlot,
        SlotEmpty,
        InsufficientFunds,
        BrigadeFull
    }

    public sealed class ShopOffer
    {
        public string Id { get; }
        public string DisplayName { get; }
        public int BasePrice { get; }
        public bool IsCompanion { get; }
        public CurrencyType Currency { get; }
        public string CurrencyId { get; }
        public bool IsPurchased { get; set; }
        public bool IsLocked { get; set; }

        public ShopOffer(string id, string displayName, int basePrice, bool isCompanion, CurrencyType currency = CurrencyType.Gold)
        {
            Id = id;
            DisplayName = displayName;
            BasePrice = Mathf.Max(1, basePrice);
            IsCompanion = isCompanion;
            Currency = currency;
            CurrencyId = ShopLogic.ToCurrencyId(currency);
        }

        public ShopOffer(string id, string displayName, int basePrice, bool isCompanion, string currencyId)
        {
            Id = id;
            DisplayName = displayName;
            BasePrice = Mathf.Max(1, basePrice);
            IsCompanion = isCompanion;
            CurrencyId = string.IsNullOrWhiteSpace(currencyId) ? "gold" : currencyId.Trim().ToLowerInvariant();
            Currency = ShopLogic.ToCurrencyType(CurrencyId);
        }
    }

    /// <summary>
    /// Pure C# shop economy and extensible multi-currency wallet supporting Gold,
    /// Diamonds, HP sacrifices, and arbitrary data-driven custom currencies.
    /// </summary>
    public sealed class ShopLogic
    {
        public const int SlotCount = 3;
        public const int BaseRerollCost = 2;
        public const int MaxRerollCost = 999;

        private readonly ShopOffer[] _slots = new ShopOffer[SlotCount];
        private readonly Dictionary<string, int> _balances = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private int _rerollCountThisWave;

        public int Gold
        {
            get => GetCurrency("gold");
            private set => _balances["gold"] = Mathf.Max(0, value);
        }

        public int Diamonds
        {
            get => GetCurrency("diamond");
            private set => _balances["diamond"] = Mathf.Max(0, value);
        }

        public IReadOnlyDictionary<string, int> Balances => _balances;
        public bool IsBlackMarket { get; private set; }
        public int RerollCountThisWave => _rerollCountThisWave;

        public ShopLogic(int initialGold = 0, int initialDiamonds = 0)
        {
            _balances["gold"] = Mathf.Max(0, initialGold);
            _balances["diamond"] = Mathf.Max(0, initialDiamonds);
        }

        public static string ToCurrencyId(CurrencyType type) => type switch
        {
            CurrencyType.Diamond => "diamond",
            CurrencyType.CurrentHP => "current_hp",
            CurrencyType.MaxHP => "max_hp",
            _ => "gold"
        };

        public static CurrencyType ToCurrencyType(string currencyId)
        {
            if (string.IsNullOrWhiteSpace(currencyId)) return CurrencyType.Gold;
            return currencyId.Trim().ToLowerInvariant() switch
            {
                "gold" => CurrencyType.Gold,
                "diamond" => CurrencyType.Diamond,
                "current_hp" => CurrencyType.CurrentHP,
                "max_hp" => CurrencyType.MaxHP,
                _ => CurrencyType.Custom
            };
        }

        public int GetCurrency(string currencyId)
        {
            if (string.IsNullOrWhiteSpace(currencyId)) return 0;
            return _balances.TryGetValue(currencyId, out int bal) ? bal : 0;
        }

        public void AddCurrency(string currencyId, int amount)
        {
            if (string.IsNullOrWhiteSpace(currencyId) || amount <= 0) return;
            int current = GetCurrency(currencyId);
            _balances[currencyId] = Mathf.Clamp(current + amount, 0, int.MaxValue);
        }

        public void AddGold(int amount) => AddCurrency("gold", amount);

        public void AddDiamonds(int amount) => AddCurrency("diamond", amount);

        public ShopOffer GetSlot(int index)
        {
            if (index < 0 || index >= SlotCount) return null;
            return _slots[index];
        }

        public void SetSlot(int index, ShopOffer offer)
        {
            if (index < 0 || index >= SlotCount) return;
            _slots[index] = offer;
        }

        public void ToggleLock(int index)
        {
            if (index < 0 || index >= SlotCount || _slots[index] == null || _slots[index].IsPurchased)
                return;
            _slots[index].IsLocked = !_slots[index].IsLocked;
        }

        public int GetDiscountedPrice(int basePrice, float shopDiscount, int currentWave = 1)
        {
            int wave = Mathf.Max(1, currentWave);
            float inflation = 1f + (wave - 1) * 0.15f;
            float clampedDiscount = Mathf.Clamp(shopDiscount, 0f, 0.5f); // 50% hard cap
            return Mathf.Max(1, Mathf.RoundToInt(basePrice * inflation * (1f - clampedDiscount)));
        }

        public int GetOfferFinalPrice(ShopOffer offer, float shopDiscount, int currentWave = 1)
        {
            if (offer == null) return 0;
            if (string.Equals(offer.CurrencyId, "gold", StringComparison.OrdinalIgnoreCase))
            {
                return GetDiscountedPrice(offer.BasePrice, shopDiscount, currentWave);
            }
            // Black Market / custom currency prices gently scale every 3 waves (+1 at Wave 4+, +2 at Wave 7+)
            int waveBump = (Mathf.Max(1, currentWave) - 1) / 3;
            return offer.BasePrice + waveBump;
        }

        public int GetCurrentRerollCost(float rerollDiscount = 0f)
        {
            float multiplier = Mathf.Pow(2f, Mathf.Min(_rerollCountThisWave, 10));
            int raw = Mathf.Min(MaxRerollCost, Mathf.RoundToInt(BaseRerollCost * multiplier));
            float clampedDiscount = Mathf.Clamp(rerollDiscount, 0f, 0.8f);
            return Mathf.Max(1, Mathf.RoundToInt(raw * (1f - clampedDiscount)));
        }

        public bool TryReroll(Func<int, ShopOffer> offerGenerator, float rerollDiscount = 0f)
        {
            int cost = GetCurrentRerollCost(rerollDiscount);
            if (Gold < cost) return false;

            Gold -= cost;
            _rerollCountThisWave++;

            for (int i = 0; i < SlotCount; i++)
            {
                if (_slots[i] != null && _slots[i].IsLocked && !_slots[i].IsPurchased)
                {
                    continue;
                }
                _slots[i] = offerGenerator?.Invoke(i);
            }
            return true;
        }

        public ShopPurchaseResult TryPurchase(
            int index,
            float shopDiscount,
            int currentCompanions,
            int maxCompanions)
        {
            return TryPurchase(index, shopDiscount, currentCompanions, maxCompanions, currentHP: 999, maxHP: 999, out _, out _, currentWave: 1);
        }

        public ShopPurchaseResult TryPurchase(
            int index,
            float shopDiscount,
            int currentCompanions,
            int maxCompanions,
            int currentHP,
            int maxHP,
            out int hpCost,
            out int maxHpCost,
            int currentWave = 1,
            bool canMergeExistingCompanion = false)
        {
            hpCost = 0;
            maxHpCost = 0;

            if (index < 0 || index >= SlotCount) return ShopPurchaseResult.InvalidSlot;

            var offer = _slots[index];
            if (offer == null || offer.IsPurchased) return ShopPurchaseResult.SlotEmpty;

            if (offer.IsCompanion && currentCompanions >= maxCompanions && !canMergeExistingCompanion)
            {
                return ShopPurchaseResult.BrigadeFull;
            }

            int finalPrice = GetOfferFinalPrice(offer, shopDiscount, currentWave);
            string cid = offer.CurrencyId;

            if (string.Equals(cid, "current_hp", StringComparison.OrdinalIgnoreCase))
            {
                if (currentHP <= finalPrice) return ShopPurchaseResult.InsufficientFunds; // Never self-kill
                hpCost = finalPrice;
            }
            else if (string.Equals(cid, "max_hp", StringComparison.OrdinalIgnoreCase))
            {
                if (maxHP - finalPrice < 1) return ShopPurchaseResult.InsufficientFunds; // Never drop MaxHP below 1
                maxHpCost = finalPrice;
            }
            else
            {
                int balance = GetCurrency(cid);
                if (balance < finalPrice) return ShopPurchaseResult.InsufficientFunds;
                _balances[cid] = balance - finalPrice;
            }

            offer.IsPurchased = true;
            offer.IsLocked = false;
            return ShopPurchaseResult.Success;
        }

        public void OnNewWaveShopOpened(Func<int, ShopOffer> offerGenerator, bool isBlackMarket = false)
        {
            IsBlackMarket = isBlackMarket;
            _rerollCountThisWave = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!isBlackMarket && _slots[i] != null && _slots[i].IsLocked && !_slots[i].IsPurchased)
                {
                    continue;
                }
                _slots[i] = offerGenerator?.Invoke(i);
            }
        }
    }
}
