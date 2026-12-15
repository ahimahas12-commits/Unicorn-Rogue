using UnityEngine;
using UnityEngine.EventSystems;

namespace UnicornRogue.Battle
{
    /// <summary>수동 모드 스킬 버튼에 마우스를 올리면 그 스킬 설명을 보여준다.</summary>
    public class CommandSkillButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public BattleCommandPanel panel;
        public int index;

        public void OnPointerEnter(PointerEventData eventData) { if (panel != null) panel.OnHoverSkill(index); }
        public void OnPointerExit(PointerEventData eventData)  { if (panel != null) panel.OnHoverSkill(-1); }
    }
}
