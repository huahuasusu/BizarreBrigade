using System;
using BizarreBrigade.Core;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    public enum ShopInteractType
    {
        None,
        OfferSlot,
        RerollStation,
        NextWavePortal
    }

    /// <summary>
    /// Physical in-world Shop stage modeled after Bizarre Brigade:
    /// Octopus shopkeeper, 3 walkable item crates, reroll pedestal, and bottom next-wave portal.
    /// </summary>
    public sealed class ShopArenaController : MonoBehaviour
    {
        private GameManager _gm;
        private PlayerController _player;
        private CompanionManager _companions;

        private GameObject _root;
        private SpriteRenderer _shopkeeperSr;
        private readonly GameObject[] _slotObjects = new GameObject[ShopLogic.SlotCount];
        private readonly SpriteRenderer[] _slotItemIcons = new SpriteRenderer[ShopLogic.SlotCount];
        private GameObject _rerollObj;
        private GameObject _portalObj;

        private readonly Vector3[] _slotPositions =
        {
            new Vector3(-3.2f, 2.2f, 0f),
            new Vector3(0f, 2.2f, 0f),
            new Vector3(3.2f, 2.2f, 0f)
        };
        private readonly Vector3 _rerollPosition = new Vector3(0f, 4.4f, 0f);
        private readonly Vector3 _portalPosition = new Vector3(0f, -1.8f, 0f);

        public ShopInteractType CurrentInteractType { get; private set; }
        public int CurrentSlotIndex { get; private set; } = -1;

        public void Initialize(GameManager gm, PlayerController player, CompanionManager companions)
        {
            _gm = gm;
            _player = player;
            _companions = companions;
            BuildShopProps();
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.SetActive(visible);
            if (visible)
            {
                RefreshCrateVisuals();
                if (_player != null)
                {
                    _player.transform.position = new Vector3(0f, -0.2f, 0f);
                }
            }
            else
            {
                CurrentInteractType = ShopInteractType.None;
                CurrentSlotIndex = -1;
            }
        }

        public void RefreshCrateVisuals()
        {
            if (_gm == null || _companions == null) return;
            if (_shopkeeperSr != null)
            {
                _shopkeeperSr.sprite = RuntimeSpriteFactory.GetPixelSprite(
                    _gm.Shop.IsBlackMarket ? PixelSpriteKind.BlackMarketOctopus : PixelSpriteKind.ShopkeeperOctopus);
            }

            for (int i = 0; i < ShopLogic.SlotCount; i++)
            {
                ShopOffer offer = _gm.Shop.GetSlot(i);
                bool show = offer != null && !offer.IsPurchased;
                if (_slotItemIcons[i] != null)
                {
                    _slotItemIcons[i].enabled = show;
                    if (show)
                    {
                        var entry = _companions.GetCatalogEntry(offer.Id);
                        if (entry != null)
                        {
                            _slotItemIcons[i].sprite = RuntimeSpriteFactory.GetPixelSprite(entry.SpriteKind);
                            _slotItemIcons[i].color = Color.white;
                        }
                    }
                }
            }
        }

        public void Tick(float dt)
        {
            if (_root == null || !_root.activeSelf || _player == null) return;

            // Allow free movement inside shop room
            _player.TickMovementOnly(dt);

            Vector3 pPos = _player.transform.position;
            CurrentInteractType = ShopInteractType.None;
            CurrentSlotIndex = -1;

            float bestDistSq = 1.65f * 1.65f;
            for (int i = 0; i < ShopLogic.SlotCount; i++)
            {
                float d = (pPos - _slotPositions[i]).sqrMagnitude;
                if (d < bestDistSq)
                {
                    bestDistSq = d;
                    CurrentInteractType = ShopInteractType.OfferSlot;
                    CurrentSlotIndex = i;
                }
            }

            if ((pPos - _rerollPosition).sqrMagnitude < 1.5f * 1.5f)
            {
                CurrentInteractType = ShopInteractType.RerollStation;
            }
            else if ((pPos - _portalPosition).sqrMagnitude < 1.35f * 1.35f)
            {
                CurrentInteractType = ShopInteractType.NextWavePortal;
            }

            // Interact with J or E
            if (Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.E))
            {
                TriggerCurrentInteraction();
            }
        }

        public void TriggerCurrentInteraction()
        {
            if (_gm == null) return;

            if (CurrentInteractType == ShopInteractType.OfferSlot && CurrentSlotIndex >= 0)
            {
                TryBuySlot(CurrentSlotIndex);
            }
            else if (CurrentInteractType == ShopInteractType.RerollStation)
            {
                TryReroll();
            }
            else if (CurrentInteractType == ShopInteractType.NextWavePortal)
            {
                _gm.ContinueToNextWave();
            }
        }

        public void TryBuySlot(int index)
        {
            ShopOffer offer = _gm.Shop.GetSlot(index);
            if (offer == null || offer.IsPurchased || _player == null || _companions == null) return;

            float discount = _player.Stats.Get(StatType.ShopDiscount);
            int maxComp = _player.Stats.GetInt(StatType.MaxCompanions);
            int curHp = _player.CurrentHP;
            int maxHp = _player.Stats.GetInt(StatType.MaxHP);

            bool canMerge = offer.IsCompanion && _companions.CanMergeCompanionWhenFull(offer.Id);
            var result = _gm.Shop.TryPurchase(
                index, discount, _companions.Companions.Count, maxComp,
                curHp, maxHp, out int hpCost, out int maxHpCost,
                currentWave: _gm.StateMachine.CurrentWave,
                canMergeExistingCompanion: canMerge);

            if (result == ShopPurchaseResult.Success)
            {
                if (hpCost > 0) _player.SpendHP(hpCost);
                if (maxHpCost > 0) _player.SpendMaxHP(maxHpCost);
                _companions.ApplyPurchasedOffer(offer);
                RefreshCrateVisuals();
                AudioManager.Instance?.Play(SfxKind.ShopBuy, 0.40f);
                FloatingTextManager.Instance?.SpawnText(_slotPositions[index], $"获得 {offer.DisplayName}!", new Color(0.4f, 1f, 0.5f));
            }
            else if (result == ShopPurchaseResult.InsufficientFunds)
            {
                string msg = offer.Currency switch
                {
                    CurrencyType.Diamond => "钻石不足!",
                    CurrencyType.CurrentHP => "当前血量不足!",
                    CurrencyType.MaxHP => "血量上限不足!",
                    _ => "金币不足!"
                };
                FloatingTextManager.Instance?.SpawnText(_slotPositions[index], msg, new Color(1f, 0.35f, 0.35f));
            }
            else if (result == ShopPurchaseResult.BrigadeFull)
            {
                FloatingTextManager.Instance?.SpawnText(_slotPositions[index], "旅伴已满!", new Color(1f, 0.7f, 0.25f));
            }
        }

        public void TryReroll()
        {
            if (_player == null || _companions == null) return;
            float rerollDiscount = _player.Stats.Get(StatType.RerollDiscount);
            bool isBm = _gm.Shop.IsBlackMarket;
            if (_gm.Shop.TryReroll(idx => _companions.GenerateRandomOffer(idx, isBm), rerollDiscount))
            {
                RefreshCrateVisuals();
                AudioManager.Instance?.Play(SfxKind.ShopReroll, 0.38f);
                FloatingTextManager.Instance?.SpawnText(_rerollPosition, "已刷新!", Color.cyan);
            }
            else
            {
                FloatingTextManager.Instance?.SpawnText(_rerollPosition, "金币不足!", new Color(1f, 0.35f, 0.35f));
            }
        }

        private void BuildShopProps()
        {
            _root = new GameObject("ShopArenaRoot");
            _root.transform.SetParent(transform);

            // Octopus Boss backdrop (swaps sprite when Black Market spawns)
            var keeperObj = CreatePixelProp("Shopkeeper_Octopus", new Vector3(0f, 5.2f, 0f), PixelSpriteKind.ShopkeeperOctopus, -2, new Vector3(1.5f, 1.5f, 1f));
            _shopkeeperSr = keeperObj.GetComponent<SpriteRenderer>();

            // Reroll pedestal
            _rerollObj = CreatePixelProp("RerollPedestal", _rerollPosition, PixelSpriteKind.RerollButton, 0, Vector3.one);

            // 3 Wooden Crate Stalls
            for (int i = 0; i < ShopLogic.SlotCount; i++)
            {
                _slotObjects[i] = CreatePixelProp($"Crate_{i}", _slotPositions[i], PixelSpriteKind.Crate, 0, new Vector3(1.4f, 1.3f, 1f));
                var iconObj = CreatePixelProp($"OfferIcon_{i}", _slotPositions[i] + new Vector3(0f, 0.48f, 0f), PixelSpriteKind.Coin, 2, Vector3.one * 0.8f);
                iconObj.transform.SetParent(_slotObjects[i].transform);
                _slotItemIcons[i] = iconObj.GetComponent<SpriteRenderer>();
            }

            // Bottom Next-Wave Portal
            _portalObj = CreatePixelProp("NextWavePortal", _portalPosition, PixelSpriteKind.NextPortal, -1, Vector3.one);
        }

        private GameObject CreatePixelProp(string objName, Vector3 pos, PixelSpriteKind kind, int sortingOrder, Vector3 scale)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(_root.transform);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = RuntimeSpriteFactory.GetPixelSprite(kind);
            sr.sortingOrder = sortingOrder;
            return go;
        }
    }
}
