using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 유닛 상세의 스킬 칸 하나. 오브젝트는 빌드 스크립트가 만들고, 여기서는 글자·색만 바꾼다.
    /// 마우스를 올리면 UnitDetailView의 설명창에 스킬 설명을 띄운다.
    /// </summary>
    public class SkillSlotView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [Header("빌드 스크립트가 연결")]
        public UnitDetailView owner;
        public Image background;
        public Text label;
        public Color learnedColor = Color.white;
        [Header("잠긴 기술 (12-22): 이름은 어둡게 · 오른쪽에 자물쇠 + 작은 조건 글")]
        public Text lockedLabel;
        public GameObject lockRoot;
        public Text lockText;
        [Range(0f, 1f)] public float lockedDim = 0.4f;
        public Color lockedTextColor = new Color(0.58f, 0.58f, 0.62f);

        private string tooltip;

        /// <param name="skillName">스킬 이름 (없으면 null)</param>
        /// <param name="description">설명창에 보일 글 (없으면 null)</param>
        /// <param name="need">자물쇠 밑 작은 글 (예: "숙련 1")</param>
        /// <param name="needLong">설명창에 보일 조건 (예: "숙련도 1단계에 습득")</param>
        public void Set(string skillName, string description, bool learned, string need, string needLong)
        {
            bool hasSkill = !string.IsNullOrEmpty(skillName);
            bool open = learned && hasSkill;
            background.color = open ? learnedColor : Dim(learnedColor);
            label.gameObject.SetActive(learned);
            if (lockedLabel != null) lockedLabel.gameObject.SetActive(!learned);
            if (lockRoot != null) lockRoot.SetActive(!learned);

            if (!learned)
            {
                if (lockedLabel != null)
                {
                    lockedLabel.text = hasSkill ? skillName : "-";
                    lockedLabel.color = lockedTextColor;
                }
                if (lockText != null) lockText.text = need;
                tooltip = hasSkill ? $"{skillName}  <color=#aaaaaa>({needLong})</color>\n{description}" : null;
            }
            else
            {
                label.text = hasSkill ? skillName : "-";
                label.color = Color.white;
                tooltip = hasSkill ? $"{skillName}\n{description}" : null;
            }
        }

        /// <summary>잠긴 기술 조건: 아군 = 숙련도 단계, 적 (숙련도 없음) = 레벨.</summary>
        public static string NeedShort(bool active, int i, bool byLevel)
        {
            if (byLevel) return $"Lv.{(active ? UnitData.ActiveLearnLevels : UnitData.PassiveLearnLevels)[i]}";
            return $"숙련 {(active ? UnitData.ActiveMasterySteps : UnitData.PassiveMasterySteps)[i]}";
        }

        public static string NeedLong(bool active, int i, bool byLevel)
        {
            if (byLevel) return $"Lv.{(active ? UnitData.ActiveLearnLevels : UnitData.PassiveLearnLevels)[i]}에 습득";
            return $"숙련도 {(active ? UnitData.ActiveMasterySteps : UnitData.PassiveMasterySteps)[i]}단계에 습득";
        }

        private Color Dim(Color c) => new Color(c.r * lockedDim, c.g * lockedDim, c.b * lockedDim, c.a);

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null && !string.IsNullOrEmpty(tooltip)) owner.ShowTooltip(tooltip);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (owner != null) owner.HideTooltip();
        }

        // 키보드 커서가 올라와도 마우스를 올린 것과 같이 설명을 보여준다
        public void OnSelect(BaseEventData eventData) => OnPointerEnter(null);
        public void OnDeselect(BaseEventData eventData) => OnPointerExit(null);

        private void OnDisable()
        {
            if (owner != null) owner.HideTooltip();
        }
    }
}
