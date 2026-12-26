using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>출진 준비의 등장 유닛 칸: 평소에는 그림만, 마우스를 올리거나 키보드 커서가 오면 이름 (12-26). 오브젝트는 빌드 스크립트가 만든다.</summary>
    public class EnemyUnitCell : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [Header("빌드 스크립트가 연결")]
        public Selectable selectable;
        public UIFrameAnimator anim;
        [Tooltip("정예일 때만 보이는 작은 글")]
        public GameObject eliteMark;
        public GameObject tip;
        public Text tipText;

        /// <summary>유닛을 보인다 (null이면 칸을 숨긴다).</summary>
        public void Bind(UnitData unit, bool elite)
        {
            gameObject.SetActive(unit != null);
            if (unit == null) return;
            anim.SetFrames(unit.idleFrames, unit.frameRate);
            anim.SetPlaying(false);
            eliteMark.SetActive(elite);
            tipText.text = (unit.isLeader ? "★" : "") + (elite ? Battle.BattleUnit.ElitePrefix : "") + unit.unitName;
        }

        public void OnPointerEnter(PointerEventData eventData) => tip.SetActive(true);
        public void OnPointerExit(PointerEventData eventData) => tip.SetActive(false);
        public void OnSelect(BaseEventData eventData) => tip.SetActive(true);
        public void OnDeselect(BaseEventData eventData) => tip.SetActive(false);

        private void OnDisable()
        {
            if (tip != null) tip.SetActive(false);
        }
    }
}
