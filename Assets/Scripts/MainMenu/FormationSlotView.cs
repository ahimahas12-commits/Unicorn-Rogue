using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 편성 화면의 칸 하나 (출진 6 · 대기 4). 클릭 = 정보 보기, 드래그해서 다른 칸에 놓기 = 자리 바꾸기.
    /// 키보드: 커서가 오면 정보 보기, 스페이스/엔터 = 집기 → 다른 칸에서 스페이스/엔터 = 자리 바꾸기.
    /// </summary>
    public class FormationSlotView : MonoBehaviour,
        IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler, ISelectHandler, ISubmitHandler, INoCursorFrame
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
        [Tooltip("회복소에 있는 유닛 색 (잠김)")]
        public Color recoveringTint = new Color(0.45f, 0.55f, 0.75f, 0.6f);
        [Tooltip("칸 위 상태 글 (회복소 남은 턴 · 쓰러짐 · 상처)")]
        public Text statusText;
        [Tooltip("상태 글 색: 보통 · 상처가 하나만 더 생기면 끝")]
        public Color statusColor = new Color(1f, 0.85f, 0.45f);
        public Color criticalColor = new Color(1f, 0.4f, 0.35f);
        [Tooltip("HP 바 (빈 칸이면 숨김)")]
        public GameObject hpRoot;
        [Tooltip("HP 바 채움 (왼쪽 기준, 가로 크기로 HP 비율 표시)")]
        public RectTransform hpFill;

        public void Bind(SquadMember member, bool selected, bool locked = false)
        {
            bool has = member != null && member.data != null;
            anim.SetFrames(has ? member.data.idleFrames : null, has ? member.data.frameRate : 10f);
            anim.SetPlaying(has && member.CanFight);
            if (anim.target != null)
                anim.target.color = !has ? Color.white : member.IsRecovering ? recoveringTint : member.IsDead ? deadTint : Color.white;
            if (statusText != null)
            {
                statusText.text = has ? StatusOf(member) : locked ? "잠긴 칸" : "";
                statusText.color = has && member.IsCritical ? criticalColor : statusColor;
            }
            frame.color = selected ? selectedColor : normalColor;
            if (hpRoot != null) hpRoot.SetActive(has);
            if (hpFill != null) hpFill.localScale = new Vector3(has ? Mathf.Clamp01(member.hpRatio) : 0f, 1f, 1f);
        }

        /// <summary>칸 위에 띄울 상태 글.</summary>
        public static string StatusOf(SquadMember m)
        {
            if (m.recovery == RecoveryKind.Revive) return $"부활 {m.recoveryTurns}턴";
            if (m.recovery == RecoveryKind.Cure) return $"치료 {m.recoveryTurns}턴";
            if (m.IsDead) return m.wounds > 0 ? $"쓰러짐 · 상처 {m.wounds}" : "쓰러짐";
            if (m.wounds > 0) return $"상처 {m.wounds} / {SquadMember.MaxWounds}";
            return "";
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
        public void OnSelect(BaseEventData e) => owner.SelectSlot(slotIndex);
        public void OnSubmit(BaseEventData e) => owner.KeyboardSubmit(slotIndex);
    }
}
