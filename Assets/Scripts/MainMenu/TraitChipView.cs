using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 편성 화면 · 모병소의 특성 칸 하나 (이름). 마우스를 올리면 특성 설명 줄에 설명을 띄운다.
    /// 오브젝트는 빌드 스크립트가 만들고, 여기서는 글자와 보이기만 바꾼다.
    /// </summary>
    public class TraitChipView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [Header("빌드 스크립트가 연결")]
        public FormationView owner;
        [Tooltip("편성 화면이 아닐 때 (모병소): 설명을 띄울 글 칸")]
        public Text tipText;
        public Text label;

        private string tooltip;

        /// <summary>특성 하나를 보인다 (null이면 칸을 숨긴다).</summary>
        public void Set(TraitInfo trait)
        {
            gameObject.SetActive(trait != null);
            if (trait == null) { tooltip = null; return; }
            label.text = trait.name;
            tooltip = $"{trait.name}: {trait.description}";
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (string.IsNullOrEmpty(tooltip)) return;
            if (owner != null) owner.ShowTraitTip(tooltip);
            if (tipText != null) tipText.text = tooltip;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (owner != null) owner.HideTraitTip();
            if (tipText != null) tipText.text = "";
        }

        // 키보드 커서가 올라와도 마우스를 올린 것과 같이 설명을 보여준다
        public void OnSelect(BaseEventData eventData) => OnPointerEnter(null);
        public void OnDeselect(BaseEventData eventData) => OnPointerExit(null);

        private void OnDisable()
        {
            if (owner != null) owner.HideTraitTip();
            if (tipText != null) tipText.text = "";
        }
    }
}
