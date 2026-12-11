// WeaponView.cs
// 作用：把四个部件的 16x 贴图从上到下紧密拼成一把手持武器；换部件时刷新外观。
// 技巧：四个子 SpriteRenderer 间距 0.5 单位（16px / PPU32），与策划案“首中后末从上到下贴合”一致。
using UnityEngine;

namespace Kitbash.Weapons
{
    /// <summary>初始房与局内共用的武器外观。</summary>
    public class WeaponView : MonoBehaviour
    {
        private readonly SpriteRenderer[] _parts = new SpriteRenderer[4];
        private WeaponRuntime _weapon;

        /// <summary>生成四个贴图层；每个 16×16 像素 = 0.5 单位。</summary>
        public void Build()
        {
            float[] ys = { 0.75f, 0.25f, -0.25f, -0.75f };
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject("Part_" + (PartSlot)i);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, ys[i], 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 11; // 盖在角色上方
                _parts[i] = sr;
            }
        }

        public void SetWeapon(WeaponRuntime weapon)
        {
            _weapon = weapon;
            Refresh();
        }

        /// <summary>按当前四部位与类型刷新贴图；武器四个部分必须齐全。</summary>
        public void Refresh()
        {
            if (_weapon == null) return;

            for (int i = 0; i < 4; i++)
            {
                var part = _weapon.Parts[i];
                _parts[i].sprite = part == null
                    ? null
                    : WeaponCatalog.LoadSprite(part.Weapon, part.Slot, 16);
            }
        }
    }
}
