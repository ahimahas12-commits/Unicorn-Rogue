using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 편성 화면의 스킬 카드 (이름 + 설명).
    ///   액티브 = 고르지 않는다 (배운 기술은 모두 쓰고, 자동 · 적은 그중 가장 좋은 것을 고른다). 배운 카드는 밝게.
    ///   패시브 = 스위치 (각각 켜고 끄기): 오른쪽 ON / OFF 표시, 켜진 카드는 노란 테두리, 꺼진 카드는 어둡게.
    /// 표시 오브젝트는 빌드 스크립트가 만들고, 여기서는 보이기/숨기기와 색만 바꾼다.
    /// </summary>
    public class FormationSkillCard : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Button button;
        public Image highlight;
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

        [Header("액티브 = 라디오 버튼 / 패시브 = ON · OFF")]
        public bool isPassive;
        public GameObject radio;
        public Image radioDot;
        public Image toggleBadge;
        public Text toggleText;
        public Color onColor = new Color(0.3f, 0.75f, 0.35f);
        public Color offColor = new Color(0.4f, 0.4f, 0.45f);
        [Tooltip("고르지 않은 액티브 · 꺼진 패시브의 어둡기 (1 = 그대로)")]
        [Range(0f, 1f)] public float dimFactor = 0.5f;

        /// <param name="skillName">없으면 null</param>
        /// <param name="equipped">액티브 = 장착 중, 패시브 = 켜짐</param>
        /// <param name="need">잠겼을 때 자물쇠 밑 작은 글 (예: "숙련 1")</param>
        public void Set(string skillName, string description, bool learned, string need, bool equipped)
        {
            if (!isPassive) equipped = true; // 액티브: 배운 기술은 모두 쓴다
            bool has = !string.IsNullOrEmpty(skillName);
            bool usable = learned && has;
            bool dim = usable && !equipped;
            button.interactable = usable;
            highlight.enabled = usable && equipped && isPassive;
            nameBg.color = !usable ? Mul(nameColor, lockedDim) : dim ? Dim(nameColor) : nameColor;
            descBg.color = !usable ? Mul(descColor, lockedDim) : dim ? Dim(descColor) : descColor;
            if (lockRoot != null) lockRoot.SetActive(!learned);
            if (lockText != null) lockText.text = need;

            if (radio != null) radio.SetActive(false);
            if (radioDot != null) radioDot.enabled = equipped;
            if (toggleBadge != null)
            {
                toggleBadge.gameObject.SetActive(usable && isPassive);
                toggleBadge.color = equipped ? onColor : offColor;
            }
            if (toggleText != null) toggleText.text = equipped ? "ON" : "OFF";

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
            var textColor = !usable ? lockedTextColor : dim ? new Color(0.6f, 0.6f, 0.64f) : Color.white;
            nameText.color = textColor;
            descText.color = textColor;
        }

        private Color Dim(Color c) => Mul(c, dimFactor);
        private static Color Mul(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, c.a);
    }
}
