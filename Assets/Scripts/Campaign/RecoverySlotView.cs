using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>회복소의 병상 하나. 쓰러지거나 다친 유닛이 여기서 쉬고 돌아온다. 넣은 그 턴에는 [빼기].</summary>
    public class RecoverySlotView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        [Tooltip("유닛이 있을 때만 보이는 것")]
        public GameObject content;
        [Tooltip("비어 있을 때 (빈 병상)")]
        public GameObject emptyMark;
        public UIFrameAnimator anim;
        public Text nameText;
        public Text infoText;
        [Tooltip("넣은 그 턴에만 보이는 [빼기]")]
        public Button removeButton;

        public void Bind(SquadMember member, string info, bool canRemove)
        {
            bool has = member != null && member.data != null;
            content.SetActive(has);
            emptyMark.SetActive(!has);
            if (!has) return;
            anim.SetFrames(member.data.idleFrames, member.data.frameRate);
            anim.SetPlaying(false);
            nameText.text = (member.IsLeader ? "★" : "") + member.data.unitName;
            infoText.text = info;
            removeButton.gameObject.SetActive(canRemove);
        }
    }
}
