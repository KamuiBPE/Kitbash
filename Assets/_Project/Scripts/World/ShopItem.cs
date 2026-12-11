// ShopItem.cs
// 作用：商店的一件商品（部件或宝石）——价格、悬停信息、F 打开购买对话框、购买校验与售罄。
// 技巧：商品与交互物注册表共用一套“最近交互”机制，天然避免多个商品同时响应（第七章）。
using UnityEngine;
using Kitbash.Weapons;

namespace Kitbash.World
{
    /// <summary>商店商品。</summary>
    public class ShopItem : InteractableBase
    {
        public bool IsGem;
        public PartInstance Part;
        public GemType Gem;
        public int Price;
        public bool Sold;
        public InventoryModel Inventory;

        private SpriteRenderer _icon;

        public void Setup(GameBootstrap boot, InventoryModel inventory, PartInstance part, GemType gem, int price)
        {
            Inventory = inventory;
            Part = part;
            Gem = gem;
            IsGem = part == null;
            Price = price;
        }

        public void SetIcon(SpriteRenderer icon)
        {
            _icon = icon;
        }

        public override Vector2 Position => transform.position;

        public override string Prompt => Sold ? string.Empty : string.Format("F：购买 {0}（{1} 金币）", Label, Price);

        public string Label
        {
            get
            {
                if (IsGem) return GemName(Gem);
                return string.Format("{0} {1}", Part.Weapon, Part.Slot);
            }
        }

        public string Detail
        {
            get
            {
                if (IsGem) return GemName(Gem);
                string stat;
                switch (Part.Slot)
                {
                    case PartSlot.Head: stat = "HP +" + Part.StatValue; break;
                    case PartSlot.Mid: stat = "ATK +" + Part.StatValue; break;
                    case PartSlot.Rear: stat = "DEF +" + Part.StatValue + "%"; break;
                    default: stat = "ASPD +" + Part.StatValue + "%"; break;
                }
                return string.Format("{0} {1} | {2} | Sockets {3}/4", Part.Weapon, Part.Slot, stat, Part.SocketCount);
            }
        }

        public override void Interact()
        {
            if (Sold || GameBootstrap.Instance == null) return;
            GameBootstrap.Instance.ShopDialog.Open(this);
        }

        /// <summary>购买：金币足够、背包有位才成功。</summary>
        public bool TryBuy(out string message)
        {
            if (Sold) { message = "已售罄"; return false; }
            if (GameBootstrap.Instance == null) { message = "没有商店"; return false; }
            if (GameBootstrap.Instance.Gold < Price) { message = "金币不足"; return false; }
            if (Inventory == null) { message = "没有背包"; return false; }

            bool full = IsGem ? Inventory.GemsBagFull : Inventory.PartsBagFull;
            if (full) { message = "背包已满"; return false; }

            if (!GameBootstrap.Instance.TrySpendGold(Price)) { message = "金币不足"; return false; }

            bool added = IsGem ? Inventory.TryAddGem(Gem) : Inventory.TryAddPart(Part);
            if (!added) { GameBootstrap.Instance.AddGold(Price); message = "背包已满"; return false; }

            Sold = true;
            if (_icon != null) _icon.enabled = false;
            message = "购买成功";
            Debug.Log("[Shop] bought " + Label + " for " + Price);
            return true;
        }

        private static string GemName(GemType gem)
        {
            switch (gem)
            {
                case GemType.Attack: return "Attack Gem";
                case GemType.Defense: return "Defense Gem";
                case GemType.Health: return "Health Gem";
                case GemType.AttackSpeed: return "ASPD Gem";
                case GemType.Lifesteal: return "Lifesteal Gem";
                case GemType.Alchemy: return "Alchemy Gem";
                case GemType.Chaos: return "Chaos Gem";
                default: return "Purity Gem";
            }
        }
    }
}
