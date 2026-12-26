using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>출진 준비의 장수 칸: 고른 땅에 나와 있는 장수의 이름과 얼굴. 마우스를 올리거나 키보드 커서가 오면 언제 싸우는지 (12-26). 오브젝트는 빌드 스크립트가 만든다.</summary>
    public class GeneralChip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [Header("빌드 스크립트가 연결")]
        public Selectable selectable;
        public Text nameText;
        public UIFrameAnimator anim;
        public GameObject tip;
        public Text tipText;

        /// <summary>장수를 보인다 (null이면 칸을 숨긴다).</summary>
        public void Bind(UnitData general, string tipLine)
        {
            gameObject.SetActive(general != null);
            if (general == null) return;
            nameText.text = "★" + general.unitName;
            anim.SetFrames(general.idleFrames, general.frameRate);
            anim.SetPlaying(false);
            tipText.text = tipLine;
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
