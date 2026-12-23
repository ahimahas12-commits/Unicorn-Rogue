using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>가운데 유닛 목록의 한 칸. 고르면 애니메이션 + 아래에 [추가] (칸 폭의 2/3) · [수련] (숙련도 창) 버튼.</summary>
    public class UnitListCell : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public UIFrameAnimator anim;
        public Image selectFrame;
        public Button addButton;
        [Tooltip("[추가] 옆 [수련] 버튼: 누르면 숙련도 창 (12-21)")]
        public Button masteryButton;
        [Tooltip("목록 격자의 한 칸 (보이기/숨기기 단위)")]
        public GameObject slotRoot;
        [Tooltip("잠긴 장수 칸 아래 여는 조건 글 (12-23)")]
        public Text lockText;

        private bool locked;

        /// <summary>잠긴 장수: 그림을 검은 실루엣으로 + 칸 아래에 여는 조건.</summary>
        public void SetLocked(bool on, string condition)
        {
            locked = on;
            if (anim.target != null) anim.target.color = on ? new Color(0.02f, 0.02f, 0.04f) : Color.white;
            if (lockText == null) return;
            lockText.gameObject.SetActive(on);
            lockText.text = condition;
        }

        /// <summary>목록에서 보이기 / 숨기기 (격자가 알아서 빈칸을 당긴다).</summary>
        public void SetShown(bool shown)
        {
            var go = slotRoot != null ? slotRoot : gameObject;
            if (go.activeSelf != shown) go.SetActive(shown);
        }

        public void Bind(UnitData data)
        {
            anim.SetFrames(data != null ? data.idleFrames : null, data != null ? data.frameRate : 10f);
            SetSelected(false, false, false);
        }

        public void SetSelected(bool selected, bool canAdd, bool masteryOpen)
        {
            selectFrame.enabled = selected;
            anim.SetPlaying(selected && !locked);
            addButton.gameObject.SetActive(selected && !locked);
            addButton.interactable = canAdd;
            if (masteryButton != null) masteryButton.gameObject.SetActive(selected && !locked && masteryOpen);
        }
    }
}
