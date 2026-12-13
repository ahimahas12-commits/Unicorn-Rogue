using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>편성 화면의 칸 하나 (출진 6 · 대기 4). 클릭 = 정보 보기, 드래그해서 다른 칸에 놓기 = 자리 바꾸기.</summary>
    public class FormationSlotView : MonoBehaviour,
        IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        [Header("빌드 스크립트가 연결")]
        public FormationView owner;
        public int slotIndex;
        public UIFrameAnimator anim;
        [Tooltip("고르면 색이 바뀌는 그림 (출진 = 바닥, 대기 = 테두리)")]
        public Image frame;
        public Color normalColor = Color.white;
        public Color selectedColor = new Color(1f, 0.85f, 0.3f);
        public Color deadTint = new Color(0.35f, 0.35f, 0.35f, 0.6f);
        [Tooltip("HP 바 (빈 칸이면 숨김)")]
        public GameObject hpRoot;
        [Tooltip("HP 바 채움 (왼쪽 기준, 가로 크기로 HP 비율 표시)")]
        public RectTransform hpFill;

        public void Bind(SquadMember member, bool selected)
        {
            bool has = member != null && member.data != null;
            anim.SetFrames(has ? member.data.idleFrames : null, has ? member.data.frameRate : 10f);
            anim.SetPlaying(has && !member.IsDead);
            if (anim.target != null) anim.target.color = has && member.IsDead ? deadTint : Color.white;
            frame.color = selected ? selectedColor : normalColor;
            if (hpRoot != null) hpRoot.SetActive(has);
            if (hpFill != null) hpFill.localScale = new Vector3(has ? Mathf.Clamp01(member.hpRatio) : 0f, 1f, 1f);
        }

        private Vector2 imageHome;
        private bool imageHomeSet;

        /// <summary>그림이 왼쪽을 보게 (적군 보기). 그림은 왼쪽 위 기준이라 뒤집은 만큼 오른쪽으로 옮긴다.</summary>
        public void SetFacingLeft(bool left)
        {
            if (anim == null || anim.target == null) return;
            var rt = anim.target.rectTransform;
            if (!imageHomeSet) { imageHome = rt.anchoredPosition; imageHomeSet = true; }
            float w = rt.rect.width;
            rt.localScale = new Vector3(left ? -1f : 1f, 1f, 1f);
            rt.anchoredPosition = left ? imageHome + new Vector2(w, 0f) : imageHome;
        }

        public void OnPointerClick(PointerEventData e) => owner.SelectSlot(slotIndex);
        public void OnBeginDrag(PointerEventData e) => owner.BeginDrag(slotIndex, e);
        public void OnDrag(PointerEventData e) => owner.Drag(e);
        public void OnEndDrag(PointerEventData e) => owner.EndDrag();
        public void OnDrop(PointerEventData e) => owner.DropOn(slotIndex);
    }
}
