using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>회복소의 칸 하나 (부활 · 치료). 빈 칸을 누르면 넣을 유닛 목록이 열린다.</summary>
    public class RecoverySlotView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Image frame;
        public UIFrameAnimator anim;
        public Text nameText;
        public Text infoText;
        [Tooltip("비어 있을 때 글 (+ 비어 있음)")]
        public Text emptyText;
        [Tooltip("넣은 그 턴에만 보이는 [빼기]")]
        public Button removeButton;

        public Color normalColor = new Color(0.36f, 0.37f, 0.46f);
        public Color selectedColor = new Color(1f, 0.85f, 0.3f);

        public void Bind(SquadMember member, string info, bool canRemove, bool selected)
        {
            bool has = member != null && member.data != null;
            frame.color = selected ? selectedColor : normalColor;
            anim.SetFrames(has ? member.data.idleFrames : null, has ? member.data.frameRate : 10f);
            anim.SetPlaying(false);
            nameText.text = has ? (member.IsLeader ? "★" : "") + member.data.unitName : "";
            infoText.text = has ? info : "";
            if (emptyText != null) emptyText.gameObject.SetActive(!has);
            if (removeButton != null) removeButton.gameObject.SetActive(has && canRemove);
        }
    }
}
