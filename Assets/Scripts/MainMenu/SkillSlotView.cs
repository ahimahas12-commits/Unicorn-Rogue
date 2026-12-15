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
        public Color lockedColor = new Color(0.35f, 0.35f, 0.38f);

        private string tooltip;

        /// <param name="skillName">스킬 이름 (없으면 null)</param>
        /// <param name="description">설명창에 보일 글 (없으면 null)</param>
        public void Set(string skillName, string description, bool learned, int learnLevel)
        {
            bool hasSkill = !string.IsNullOrEmpty(skillName);
            background.color = learned && hasSkill ? learnedColor : lockedColor;

            if (!learned)
            {
                label.text = $"Lv.{learnLevel} 습득";
                label.color = new Color(0.7f, 0.7f, 0.7f);
                tooltip = hasSkill ? $"{skillName}  (Lv.{learnLevel}에 습득)\n{description}" : null;
            }
            else
            {
                label.text = hasSkill ? skillName : "-";
                label.color = Color.white;
                tooltip = hasSkill ? $"{skillName}\n{description}" : null;
            }
        }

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
