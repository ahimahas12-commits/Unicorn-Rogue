using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 편성 화면의 스킬 카드 (이름 + 설명). 보기만 한다: 배운 액티브는 모두 쓰고, 패시브는 늘 켜져 있다 (12-25).
    /// 표시 오브젝트는 빌드 스크립트가 만들고, 여기서는 보이기/숨기기와 색만 바꾼다.
    /// </summary>
    public class FormationSkillCard : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Button button;
        public Image nameBg;
        public Text nameText;
        public Image descBg;
        public Text descText;
        public Color nameColor = Color.white;
        public Color descColor = Color.white;
        [Header("잠긴 기술 (12-22): 이름 · 설명을 어둡게 보여주고 오른쪽 위에 자물쇠 + 작은 조건 글")]
        public GameObject lockRoot;
        public Text lockText;
        [Range(0f, 1f)] public float lockedDim = 0.4f;
        public Color lockedTextColor = new Color(0.58f, 0.58f, 0.62f);

        /// <param name="skillName">없으면 null</param>
        /// <param name="need">잠겼을 때 자물쇠 밑 작은 글 (예: "잠김")</param>
        public void Set(string skillName, string description, bool learned, string need)
        {
            bool has = !string.IsNullOrEmpty(skillName);
            bool usable = learned && has;
            button.interactable = usable; // 누르는 일은 없고, 키보드 커서가 설 수 있게
            nameBg.color = usable ? nameColor : Mul(nameColor, lockedDim);
            descBg.color = usable ? descColor : Mul(descColor, lockedDim);
            if (lockRoot != null) lockRoot.SetActive(!learned);
            if (lockText != null) lockText.text = need;

            if (!has)
            {
                nameText.text = "-";
                descText.text = "";
            }
            else
            {
                nameText.text = skillName;
                descText.text = description;
            }
            var textColor = usable ? Color.white : lockedTextColor;
            nameText.color = textColor;
            descText.color = textColor;
        }

        private static Color Mul(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, c.a);
    }
}
