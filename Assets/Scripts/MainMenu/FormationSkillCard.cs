using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>편성 화면의 스킬 카드 (이름 + 설명). 클릭 = 장착, 장착된 카드는 노란 테두리.</summary>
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
        public Color lockedNameColor = new Color(0.32f, 0.32f, 0.35f);
        public Color lockedDescColor = new Color(0.24f, 0.24f, 0.27f);

        /// <param name="skillName">없으면 null</param>
        public void Set(string skillName, string description, bool learned, int learnLevel, bool equipped)
        {
            bool has = !string.IsNullOrEmpty(skillName);
            bool usable = learned && has;
            button.interactable = usable;
            highlight.enabled = usable && equipped;
            nameBg.color = usable ? nameColor : lockedNameColor;
            descBg.color = usable ? descColor : lockedDescColor;

            if (!has)
            {
                nameText.text = learned ? "-" : $"Lv.{learnLevel} 습득";
                descText.text = "";
            }
            else if (!learned)
            {
                nameText.text = $"{skillName}  (Lv.{learnLevel} 습득)";
                descText.text = description;
            }
            else
            {
                nameText.text = skillName;
                descText.text = description;
            }
            var textColor = usable ? Color.white : new Color(0.65f, 0.65f, 0.68f);
            nameText.color = textColor;
            descText.color = textColor;
        }
    }
}
