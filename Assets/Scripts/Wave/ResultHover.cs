using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.Wave
{
    /// <summary>웨이브 결과 화면의 유닛 · 보상 칸: 마우스를 올리거나 키보드 커서가 오면 설명 창을 띄운다 (12-26). 보일 것이 없으면 커서도 지나친다. 오브젝트는 빌드 스크립트가 만든다.</summary>
    public class ResultHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, INoCursorFrame
    {
        [Header("빌드 스크립트가 연결")]
        public WaveResultPanel panel;
        public Selectable selectable;
        [Tooltip("설명 창의 아래 가운데가 올 자리")]
        public RectTransform tipPoint;

        [HideInInspector] public string left = "", right = "";
        [HideInInspector] public int rows;

        /// <summary>오른 능력치: 이름과 숫자를 줄마다</summary>
        public void SetStats(string names, string values, int lineCount) => Set(names, values, lineCount);
        public void SetText(string text) => Set(text, "", 1);
        public void Clear() => Set("", "", 0);

        private void Set(string l, string r, int n)
        {
            left = l;
            right = r;
            rows = n;
            selectable.interactable = l != "";
        }

        private void Show()
        {
            if (left != "") panel.ShowTip(this);
        }

        public void OnPointerEnter(PointerEventData eventData) => Show();
        public void OnPointerExit(PointerEventData eventData) => panel.HideTip();
        public void OnSelect(BaseEventData eventData) => Show();
        public void OnDeselect(BaseEventData eventData) => panel.HideTip();
    }
}
