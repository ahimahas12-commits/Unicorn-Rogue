using UnityEngine;
using UnityEngine.EventSystems;

namespace UnicornRogue.Wave
{
    /// <summary>마우스가 올라왔거나 키보드 커서가 온 칸을 전해 받는 창 (보상 고르기 · 가방).</summary>
    public interface IHoverPanel
    {
        /// <param name="mouse">true = 마우스, false = 키보드 커서</param>
        void OnHover(int id, bool on, bool mouse);
    }

    /// <summary>칸 하나의 마우스 올림 · 키보드 커서를 창에 알린다 (12-27). 테두리는 창이 직접 그린다. 빌드 스크립트가 붙인다.</summary>
    public class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, INoCursorFrame
    {
        [Tooltip("IHoverPanel인 창")]
        public MonoBehaviour panel;
        public int id;

        private void Send(bool on, bool mouse) { if (panel is IHoverPanel p) p.OnHover(id, on, mouse); }

        public void OnPointerEnter(PointerEventData eventData) => Send(true, true);
        public void OnPointerExit(PointerEventData eventData) => Send(false, true);
        public void OnSelect(BaseEventData eventData) => Send(true, false);
        public void OnDeselect(BaseEventData eventData) => Send(false, false);
    }
}
