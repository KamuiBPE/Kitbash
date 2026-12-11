// Interactables.cs
// 作用：可交互物的统一接口与注册表（宝箱、商店商品、后续传送门都可接入），以及宝箱实现。
// 技巧：玩家每帧只找最近的一个交互物，按 F 触发，避免多个触发器同时响应（第七章的防误触问题）。
using System.Collections.Generic;
using UnityEngine;

namespace Kitbash.World
{
    /// <summary>可交互物：提示文本 + 交互动作。</summary>
    public interface IInteractable
    {
        Vector2 Position { get; }
        string Prompt { get; }
        void Interact();
    }

    /// <summary>交互物基类：自动进出注册表。</summary>
    public abstract class InteractableBase : MonoBehaviour, IInteractable
    {
        public abstract Vector2 Position { get; }
        public abstract string Prompt { get; }
        public abstract void Interact();

        protected virtual void OnEnable() => InteractableRegistry.All.Add(this);
        protected virtual void OnDisable() => InteractableRegistry.All.Remove(this);
    }

    /// <summary>交互物注册表。</summary>
    public static class InteractableRegistry
    {
        public static readonly List<InteractableBase> All = new List<InteractableBase>();

        public static InteractableBase Nearest(Vector2 point, float maxDistance)
        {
            InteractableBase best = null;
            float bestDistance = maxDistance;
            for (int i = 0; i < All.Count; i++)
            {
                var item = All[i];
                if (item == null) continue;
                float d = Vector2.Distance(point, item.Position);
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = item;
            }
            return best;
        }
    }

    /// <summary>宝箱：靠近按 F 打开，产出 5.7 的部件与宝石。</summary>
    public class Chest : InteractableBase
    {
        public int Layer;
        public bool Opened;

        private SpriteRenderer _sr;

        public override Vector2 Position => transform.position;
        public override string Prompt => Opened ? string.Empty : "F: OPEN CHEST";

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
        }

        public override void Interact()
        {
            if (Opened) return;
            Opened = true;
            if (_sr != null) _sr.sprite = PixelArt.ChestSprite(true);
            if (GameBootstrap.Instance != null) GameBootstrap.Instance.OpenChest(this);
        }
    }
}
