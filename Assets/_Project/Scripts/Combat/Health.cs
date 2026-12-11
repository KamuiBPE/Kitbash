// Health.cs
// 作用：通用血量组件——玩家、练习木桩、后续小怪/Boss 共用；带受伤/死亡事件。
// 技巧：只做数值与事件，不负责受击表现，方便不同对象挂不同的受击反馈。
using System;
using UnityEngine;

namespace Kitbash.Combat
{
    /// <summary>血量与死亡状态。</summary>
    public class Health : MonoBehaviour
    {
        public int Max = 100;
        public int Current = 100;

        public bool IsDead => Current <= 0;

        public event Action<int> OnDamaged;
        public event Action OnDied;

        public void Configure(int max, bool refill)
        {
            Max = Mathf.Max(1, max);
            if (refill || Current <= 0) Current = Max;
            else Current = Mathf.Min(Current, Max);
        }

        public void Take(int amount)
        {
            if (IsDead || amount <= 0) return;
            Current = Mathf.Max(0, Current - amount);
            OnDamaged?.Invoke(amount);
            if (Current == 0) OnDied?.Invoke();
        }

        public void Heal(int amount)
        {
            if (amount <= 0 || IsDead) return;
            Current = Mathf.Min(Max, Current + amount);
        }

        /// <summary>读档/复活时直接设置当前血量。</summary>
        public void SetCurrent(int value)
        {
            Current = Mathf.Clamp(value, 0, Max);
        }
    }
}
