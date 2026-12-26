using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>아이템 한 칸 (보관함 목록 · 출진 준비에 걸린 아이템): 등급 색 테두리 + 이름 · 등급 · 효과. 오브젝트는 빌드 스크립트가 만든다.</summary>
    public class GearCardView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        [Tooltip("보관함 목록에서만: 누르면 고른다")]
        public Button button;
        [Tooltip("바깥 테두리 (고르면 금색)")]
        public Image frame;
        [Tooltip("왼쪽 등급 색 띠")]
        public Image gradeBar;
        public Text nameText;
        [Tooltip("오른쪽 위: 등급 · 가진 개수")]
        public Text gradeText;
        public Text descText;
        public Color frameColor = new Color(0.25f, 0.26f, 0.32f);
        public Color frameSelectedColor = new Color(0.78f, 0.58f, 0.16f);
        public Color emptyColor = new Color(0.58f, 0.58f, 0.62f);

        /// <param name="count">같은 아이템 수 (2개부터 보인다)</param>
        public void Bind(GearItem g, string emptyName, string emptyDesc, int count = 1, bool selected = false)
        {
            if (frame != null) frame.color = selected ? frameSelectedColor : frameColor;
            var c = g != null ? g.Color : emptyColor;
            gradeBar.color = c;
            nameText.text = g != null ? g.Name : emptyName;
            nameText.color = c;
            gradeText.text = g == null ? "" : g.GradeName + (count > 1 ? $" ×{count}" : "");
            gradeText.color = c;
            descText.text = g != null ? g.Desc : emptyDesc;
            descText.color = g != null ? Color.white : emptyColor;
        }
    }
}
