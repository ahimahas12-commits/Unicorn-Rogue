using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>회복소의 병상 하나. 빈 병상을 눌러 고르면 금색 테두리, 눕힐 유닛을 고르면 흐리게 미리 보인다 (12-26). 쓰러지거나 다친 유닛이 여기서 쉬고 돌아온다. 넣은 그 턴에는 [빼기].</summary>
    public class RecoverySlotView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        [Tooltip("병상 전체 (비어 있을 때만 눌린다)")]
        public Button button;
        [Tooltip("테두리 (고른 병상 = 금색)")]
        public Image frame;
        [Tooltip("유닛이 있을 때만 보이는 것")]
        public GameObject content;
        [Tooltip("비어 있을 때 (빈 병상)")]
        public GameObject emptyMark;
        public UIFrameAnimator anim;
        public Text nameText;
        public Text infoText;
        [Tooltip("넣은 그 턴에만 보이는 [빼기]")]
        public Button removeButton;

        public Color normalColor = new Color(0.34f, 0.36f, 0.44f), selectedColor = new Color(1f, 0.85f, 0.45f);
        [Tooltip("아직 눕히지 않은 유닛 (미리 보기)")]
        public Color previewColor = new Color(1f, 1f, 1f, 0.5f);

        /// <param name="preview">member가 아직 눕지 않았다 (고르기만 함)</param>
        public void Bind(SquadMember member, string info, bool canRemove, bool selected, bool preview)
        {
            button.interactable = member == null || preview;
            frame.color = selected ? selectedColor : normalColor;
            bool has = member != null && member.data != null;
            content.SetActive(has);
            emptyMark.SetActive(!has);
            if (!has) return;
            anim.SetFrames(member.data.idleFrames, member.data.frameRate);
            anim.SetPlaying(false);
            anim.target.color = preview ? previewColor : Color.white;
            nameText.text = (member.IsLeader ? "★" : "") + member.data.unitName;
            infoText.text = info;
            removeButton.gameObject.SetActive(canRemove);
        }
    }
}
