using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 편성의 장착 아이템 칸 (12-25): 스킬 카드와 같은 크기 · 모양. 이름 띠는 등급 색, 지도의 편성에서는 칸을 누르면 보관함이 열린다.
    /// 오브젝트는 빌드 스크립트가 만들고, 여기서는 글 · 색만 바꾼다.
    /// </summary>
    public class GearSlotView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Button button;
        [Tooltip("이름 띠 (등급 색)")]
        public Image nameBg;
        public Text nameText;
        [Tooltip("띠 오른쪽: 등급")]
        public Text gradeText;
        public Text descText;
        [Tooltip("아래 줄: 눌러서 바꾸기 · 보관함 개수 (바꿀 수 있을 때만)")]
        public Text hintText;

        [Tooltip("띠 색: 일반 · 고급 · 전설")]
        public Color[] gradeColors = { new Color(0.46f, 0.48f, 0.54f), new Color(0.44f, 0.29f, 0.6f), new Color(0.78f, 0.44f, 0.12f) };
        [Tooltip("비어 있을 때의 띠 색")]
        public Color emptyColor = new Color(0.25f, 0.26f, 0.32f);
        public Color emptyTextColor = new Color(0.62f, 0.63f, 0.68f);

        /// <param name="canChange">누르면 보관함을 여는가 (지도의 편성)</param>
        /// <param name="stored">보관함의 아이템 수</param>
        public void Bind(GearItem g, bool canChange, int stored)
        {
            nameBg.color = g != null ? gradeColors[(int)g.grade] : emptyColor;
            nameText.text = g != null ? g.Name : "비어 있음";
            nameText.color = g != null ? Color.white : emptyTextColor;
            gradeText.text = g != null ? g.GradeName : "";
            descText.text = g != null ? g.Desc : "웨이브를 끝까지 이기면 아이템을 얻는다.";
            descText.color = g != null ? Color.white : emptyTextColor;
            button.interactable = canChange;
            hintText.text = canChange ? $"눌러서 {(g != null ? "바꾸기" : "끼기")} · 보관함 {stored}개" : "";
        }
    }
}
