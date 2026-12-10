using System.Collections.Generic;
using BizarreBrigade.Core;
using UnityEngine;
using UnityEngine.Pool;

namespace BizarreBrigade.Gameplay
{
    /// <summary>
    /// Manages Coins (with Loot Merging > 100), Hearts, Diamonds, and random Arena Chests.
    /// </summary>
    public sealed class DropManager : MonoBehaviour
    {
        public const int MaxUnmergedCoins = 100;

        [SerializeField] private DropItem coinPrefab;
        [SerializeField] private float magnetSpeed = 14f;

        private readonly List<DropItem> _activeDrops = new List<DropItem>(128);
        private ObjectPool<DropItem> _pool;
        private PlayerController _player;
        private ShopLogic _shop;

        public int ActiveCoinCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _activeDrops.Count; i++)
                {
                    if (_activeDrops[i].Kind == DropKind.Coin) count++;
                }
                return count;
            }
        }

        public void FillActiveChestPositions(List<Vector3> results)
        {
            results.Clear();
            for (int i = 0; i < _activeDrops.Count; i++)
            {
                if (_activeDrops[i].Kind == DropKind.Chest) results.Add(_activeDrops[i].transform.position);
            }
        }

        public void Initialize(PlayerController player, ShopLogic shop)
        {
            _player = player;
            _shop = shop;
            if (coinPrefab == null)
            {
                var template = new GameObject("Drop_RuntimeTemplate");
                template.SetActive(false);
                template.transform.SetParent(transform);
                var sr = template.AddComponent<SpriteRenderer>();
                sr.sprite = RuntimeSpriteFactory.GetPixelSprite(PixelSpriteKind.Coin);
                sr.sortingOrder = 2;
                coinPrefab = template.AddComponent<DropItem>();
            }
            _pool = new ObjectPool<DropItem>(
                createFunc: () => Instantiate(coinPrefab, transform),
                actionOnGet: c => c.gameObject.SetActive(true),
                actionOnRelease: c => c.gameObject.SetActive(false),
                actionOnDestroy: c => { if (c != null) Destroy(c.gameObject); },
                collectionCheck: false,
                defaultCapacity: 64,
                maxSize: 180);
        }

        public void SpawnCoin(Vector3 pos, int value = 1)
        {
            if (coinPrefab == null) return;

            if (ActiveCoinCount >= MaxUnmergedCoins)
            {
                DropItem nearest = FindNearestCoin(pos);
                if (nearest != null)
                {
                    nearest.Value += value;
                    nearest.transform.localScale = Vector3.one * 1.35f;
                    return;
                }
            }

            SpawnDrop(pos, DropKind.Coin, value, PixelSpriteKind.Coin, Vector3.one);
        }

        public void SpawnHeart(Vector3 pos, int healAmount = 3)
        {
            SpawnDrop(pos, DropKind.Heart, healAmount, PixelSpriteKind.Heart, Vector3.one);
        }

        public void SpawnDiamond(Vector3 pos, int count = 1)
        {
            SpawnDrop(pos, DropKind.Diamond, count, PixelSpriteKind.Diamond, Vector3.one * 1.15f);
        }

        public void SpawnCurrency(string currencyId, Vector3 pos, int amount = 1)
        {
            if (string.IsNullOrWhiteSpace(currencyId) || string.Equals(currencyId, "gold", System.StringComparison.OrdinalIgnoreCase))
            {
                SpawnCoin(pos, amount);
                return;
            }
            if (string.Equals(currencyId, "diamond", System.StringComparison.OrdinalIgnoreCase))
            {
                SpawnDiamond(pos, amount);
                return;
            }

            var currCfg = ConfigDatabase.GetOrLoadDefault().GetCurrency(currencyId);
            Color tint = Color.magenta;
            if (currCfg != null && ColorUtility.TryParseHtmlString(currCfg.colorHex, out var parsed)) tint = parsed;
            SpawnDrop(pos, DropKind.CustomCurrency, amount, PixelSpriteKind.Diamond, Vector3.one * 1.1f, currencyId, tint);
        }

        public void SpawnChest(Vector3 pos)
        {
            SpawnDrop(pos, DropKind.Chest, 1, PixelSpriteKind.Chest, Vector3.one * 1.25f);
        }

        private void SpawnDrop(Vector3 pos, DropKind kind, int value, PixelSpriteKind spriteKind, Vector3 scale, string currencyId = "gold", Color? tint = null)
        {
            if (coinPrefab == null || _pool == null) return;
            DropItem item = _pool.Get();
            item.transform.position = pos;
            item.transform.localScale = scale;
            item.Kind = kind;
            item.CurrencyId = currencyId;
            item.Value = value;
            item.IsMagnetized = false;

            var sr = item.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.sprite = RuntimeSpriteFactory.GetPixelSprite(spriteKind);
                sr.color = tint ?? Color.white;
                sr.sortingOrder = kind == DropKind.Chest ? 3 : 2;
            }
            _activeDrops.Add(item);
        }

        public void Tick(float dt)
        {
            if (_player == null) return;

            Vector3 playerPos = _player.transform.position;
            float pickupRange = _player.Stats.Get(StatType.PickupRange);
            float rangeSq = pickupRange * pickupRange;
            const float collectSq = 0.55f * 0.55f;
            const float chestOpenSq = 0.95f * 0.95f;

            for (int i = _activeDrops.Count - 1; i >= 0; i--)
            {
                DropItem item = _activeDrops[i];
                Vector3 toPlayer = playerPos - item.transform.position;
                float distSq = toPlayer.sqrMagnitude;

                if (item.Kind == DropKind.Chest)
                {
                    if (distSq <= chestOpenSq)
                    {
                        Vector3 chestPos = item.transform.position;
                        _activeDrops.RemoveAt(i);
                        _pool.Release(item);
                        OpenChestRewards(chestPos);
                    }
                    continue;
                }

                if (!item.IsMagnetized && distSq <= rangeSq)
                {
                    item.IsMagnetized = true;
                }

                if (item.IsMagnetized)
                {
                    if (distSq <= collectSq)
                    {
                        ApplyPickup(item);
                        _activeDrops.RemoveAt(i);
                        _pool.Release(item);
                        continue;
                    }
                    item.transform.position += toPlayer.normalized * (magnetSpeed * dt);
                }
            }
        }

        private void OpenChestRewards(Vector3 pos)
        {
            float treasureBonus = _player != null ? _player.Stats.Get(StatType.Treasure) : 0f;
            int diamonds = Random.value < Mathf.Clamp01(0.15f + treasureBonus * 0.01f) ? 2 : 1;
            SpawnDiamond(pos + new Vector3(-0.35f, 0.25f, 0f), diamonds);
            SpawnHeart(pos + new Vector3(0.35f, 0.25f, 0f), 3);
            SpawnCoin(pos + new Vector3(0f, -0.3f, 0f), 4);
            AudioManager.Instance?.Play(SfxKind.ChestOpen, 0.45f);
            FloatingTextManager.Instance?.SpawnText(pos, "开启宝箱!", new Color(1f, 0.88f, 0.28f), isBig: true);
        }

        private void ApplyPickup(DropItem item)
        {
            switch (item.Kind)
            {
                case DropKind.Coin:
                    _shop?.AddGold(item.Value);
                    AudioManager.Instance?.Play(SfxKind.Coin, 0.25f);
                    break;
                case DropKind.Diamond:
                    _shop?.AddDiamonds(item.Value);
                    AudioManager.Instance?.Play(SfxKind.Diamond, 0.45f);
                    FloatingTextManager.Instance?.SpawnText(_player.transform.position, $"+{item.Value} 钻石", new Color(0.25f, 0.9f, 1f), isBig: true);
                    break;
                case DropKind.CustomCurrency:
                    _shop?.AddCurrency(item.CurrencyId, item.Value);
                    var currCfg = ConfigDatabase.GetOrLoadDefault().GetCurrency(item.CurrencyId);
                    string currName = currCfg != null ? currCfg.displayName : item.CurrencyId;
                    Color textCol = Color.magenta;
                    if (currCfg != null && ColorUtility.TryParseHtmlString(currCfg.colorHex, out var c)) textCol = c;
                    AudioManager.Instance?.Play(SfxKind.Diamond, 0.42f);
                    FloatingTextManager.Instance?.SpawnText(_player.transform.position, $"+{item.Value} {currName}", textCol, isBig: true);
                    break;
                case DropKind.Heart:
                    float healMult = 1f + (_player != null ? _player.Stats.Get(StatType.ConsumableHealPct) : 0f);
                    int heal = Mathf.Max(1, Mathf.RoundToInt(item.Value * healMult));
                    _player?.Heal(heal);
                    AudioManager.Instance?.Play(SfxKind.Heart, 0.38f);
                    FloatingTextManager.Instance?.SpawnText(_player.transform.position, $"+{heal} ♥", new Color(0.35f, 1f, 0.45f));
                    break;
            }
        }

        public void CollectAllAtWaveEnd()
        {
            for (int i = _activeDrops.Count - 1; i >= 0; i--)
            {
                var item = _activeDrops[i];
                if (item.Kind == DropKind.Coin) _shop?.AddGold(item.Value);
                else if (item.Kind == DropKind.Diamond) _shop?.AddDiamonds(item.Value);
                else if (item.Kind == DropKind.CustomCurrency) _shop?.AddCurrency(item.CurrencyId, item.Value);
                _pool.Release(item);
            }
            _activeDrops.Clear();
        }

        /// <summary>
        /// Magnetically vacuums all Coins, Diamonds, and Hearts across the map into the player
        /// at wave end. Returns true once all vacuumable drops are collected.
        /// </summary>
        public bool VacuumAll(float dt)
        {
            if (_player == null)
            {
                CollectAllAtWaveEnd();
                return true;
            }

            Vector3 playerPos = _player.transform.position;
            const float vacuumSpeed = 34f;
            const float collectSq = 0.65f * 0.65f;
            int remainingMagnetables = 0;

            for (int i = _activeDrops.Count - 1; i >= 0; i--)
            {
                DropItem item = _activeDrops[i];
                if (item.Kind == DropKind.Chest)
                {
                    // Discard unopened chests cleanly on wave end (or player must touch during wave)
                    _activeDrops.RemoveAt(i);
                    _pool.Release(item);
                    continue;
                }

                item.IsMagnetized = true;
                Vector3 toPlayer = playerPos - item.transform.position;
                float distSq = toPlayer.sqrMagnitude;
                if (distSq <= collectSq)
                {
                    ApplyPickup(item);
                    _activeDrops.RemoveAt(i);
                    _pool.Release(item);
                    continue;
                }

                item.transform.position += toPlayer.normalized * (vacuumSpeed * dt);
                remainingMagnetables++;
            }

            return remainingMagnetables == 0;
        }

        private DropItem FindNearestCoin(Vector3 pos)
        {
            DropItem best = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _activeDrops.Count; i++)
            {
                if (_activeDrops[i].Kind != DropKind.Coin) continue;
                float d = (_activeDrops[i].transform.position - pos).sqrMagnitude;
                if (d < bestDistSq)
                {
                    bestDistSq = d;
                    best = _activeDrops[i];
                }
            }
            return best;
        }
    }
}
