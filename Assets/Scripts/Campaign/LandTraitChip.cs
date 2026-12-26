using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>출진 준비의 땅 특성 칸: 평소에는 이름만, 마우스를 올리거나 키보드 커서가 오면 효과 (12-26). 오브젝트는 빌드 스크립트가 만든다.</summary>
    public class LandTraitChip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [Header("빌드 스크립트가 연결")]
        public Text label;
        public GameObject tip;
        public Text tipText;

        /// <summary>특성을 보인다 (null이거나 없는 땅이면 칸을 숨긴다).</summary>
        public void Bind(LandTrait trait)
        {
            bool on = trait != null && !trait.IsNone;
            gameObject.SetActive(on);
            if (!on) return;
            label.text = trait.traitName;
            tipText.text = trait.effectText;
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
