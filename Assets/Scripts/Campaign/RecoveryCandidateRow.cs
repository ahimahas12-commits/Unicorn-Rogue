using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>회복소에 넣을 수 있는 유닛 목록의 한 줄. 누르면 고른 칸에 들어간다.</summary>
    public class RecoveryCandidateRow : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Button button;
        public UIFrameAnimator anim;
        public Text nameText;
        public Text hpText;
        public Text costText;

        public Color affordColor = new Color(1f, 0.85f, 0.45f);
        public Color tooExpensiveColor = new Color(1f, 0.4f, 0.35f);

        public void Bind(SquadMember member, string hp, string cost, bool affordable)
        {
            bool has = member != null && member.data != null;
            gameObject.SetActive(has);
            if (!has) return;
            anim.SetFrames(member.data.idleFrames, member.data.frameRate);
            anim.SetPlaying(false);
            nameText.text = (member.IsLeader ? "★" : "") + member.data.unitName;
            hpText.text = hp;
            costText.text = cost;
            costText.color = affordable ? affordColor : tooExpensiveColor;
            button.interactable = affordable;
        }
    }
}
