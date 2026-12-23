using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>오른쪽 선택 목록의 한 줄. 고르면 옆에 "해제" 버튼.</summary>
    public class SquadRowView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public GameObject content;
        public UIFrameAnimator anim;
        public Text nameText;
        public Text levelText;
        public Image selectFrame;
        public GameObject removeButton;
        [Tooltip("아직 열지 않은 칸 글 (공적 상점에서 늘림)")]
        public Text lockedText;

        public void Bind(SquadMember member, bool selected, bool locked = false)
        {
            bool has = member != null && member.data != null;
            content.SetActive(has);
            if (lockedText != null) lockedText.gameObject.SetActive(!has && locked);
            selectFrame.enabled = has && selected;
            removeButton.SetActive(has && selected);
            if (!has) return;

            anim.SetFrames(member.data.idleFrames, member.data.frameRate);
            anim.SetPlaying(selected);
            nameText.text = (member.IsLeader ? "★" : "") + member.data.unitName;
            levelText.text = $"Lv.{member.level}";
        }
    }
}
