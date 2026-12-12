// UiClickTarget.cs
// 作用：uGUI 的点击/悬停回调桥——把 EventSystem 的指针事件转成 Action，
//       让迁移后的界面能直接复用 IMGUI 时代的“左键选中 / 右键菜单 / 悬停提示”逻辑。
// 技巧：IMGUI 里靠 Event.current 读鼠标，uGUI 里必须实现 IPointerClickHandler 等接口，
//       否则 Canvas 上的元素收不到输入。
using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Kitbash.UI
{
    /// <summary>可点击元素：左键/右键点击 + 悬停进出。</summary>
    public class UiClickTarget : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public Action<PointerEventData.InputButton> OnClick;
        public Action OnHoverEnter;
        public Action OnHoverExit;

        public void OnPointerClick(PointerEventData eventData) => OnClick?.Invoke(eventData.button);
        public void OnPointerEnter(PointerEventData eventData) => OnHoverEnter?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => OnHoverExit?.Invoke();
    }
}
