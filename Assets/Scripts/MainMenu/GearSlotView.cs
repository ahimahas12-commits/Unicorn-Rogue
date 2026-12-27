using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 편성의 장착 아이템 줄 (12-25, 12-27 새 모양): 기술 줄과 같은 크기 · 모양. 비어 있으면 점선 + 더하기 표시.
    /// 지도의 편성에서는 누르면 보관함이 열린다. 오브젝트는 빌드 스크립트가 만들고, 여기서는 그림 · 글 · 색만 바꾼다.
    /// </summary>
    public class GearSlotView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, INoCursorFrame
    {
        [Header("빌드 스크립트가 연결")]
        public FormationView owner;
        public Button button;
        [Tooltip("아이템이 있을 때의 바탕")]
        public GameObject filledRoot;
        public Image frame;
        public Image icon;
        [Tooltip("아이템이 없을 때의 점선 테두리")]
        public GameObject emptyRoot;
        public Image emptyFrame;
        public Text nameText;
        [Tooltip("오른쪽 위: 등급")]
        public Text gradeText;
        public Text descText;
        [Tooltip("아이템 그림 (GearKind 순서)")]
        public Sprite[] pictures = new Sprite[0];

        [Header("색")]
        public Color frameColor = new Color(0.27f, 0.28f, 0.34f);
        public Color hoverColor = Color.white;
        public Color descColor = new Color(0.71f, 0.74f, 0.8f);
        public Color emptyNameColor = new Color(0.6f, 0.62f, 0.69f);
        public Color emptyTextColor = new Color(0.45f, 0.47f, 0.54f);
        public Color tagColor = new Color(0.75f, 0.64f, 0.94f);

        private string title, full;

        /// <param name="canChange">누르면 보관함을 여는가 (지도의 편성)</param>
        /// <param name="stored">보관함의 아이템 수</param>
        public void Bind(GearItem g, bool canChange, int stored)
        {
            filledRoot.SetActive(g != null);
            emptyRoot.SetActive(g == null);
            if (g != null && (int)g.kind < pictures.Length) icon.sprite = pictures[(int)g.kind];
            nameText.text = g != null ? g.Name : "아이템 없음";
            nameText.color = g != null ? g.Color : emptyNameColor;
            gradeText.text = g != null ? g.GradeName + " 아이템" : "아이템";
            gradeText.color = g != null ? tagColor : emptyTextColor;
            descText.text = g != null ? g.Desc : canChange ? "눌러서 끼우기" : "";
            descText.color = g != null ? descColor : emptyTextColor;
            button.interactable = canChange || g != null; // 보기만 할 때도 키보드 커서로 설명을 볼 수 있게
            title = g != null ? g.Name : "아이템";
            string stock = canChange ? $"눌러서 {(g != null ? "바꾸기" : "끼우기")} · 보관함 {stored}개" : "";
            full = g == null ? "유닛마다 하나씩 낀다. 웨이브를 끝까지 이기면 얻는다." : g.Desc;
            if (stock != "") full += "\n" + stock;
        }

        private void Hover(bool on)
        {
            frame.color = on ? hoverColor : frameColor;
            emptyFrame.color = on ? hoverColor : frameColor;
            if (owner == null) return;
            if (on) owner.ShowSkillTip((RectTransform)transform, title, full);
            else owner.HideSkillTip();
        }

        public void OnPointerEnter(PointerEventData e) => Hover(true);
        public void OnPointerExit(PointerEventData e) => Hover(false);
        public void OnSelect(BaseEventData e) => Hover(true);
        public void OnDeselect(BaseEventData e) => Hover(false);
        private void OnDisable() => Hover(false);
    }
}
