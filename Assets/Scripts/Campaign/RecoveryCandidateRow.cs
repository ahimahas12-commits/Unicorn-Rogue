using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>회복소의 "누구를 눕힐까?" 한 줄: 그림 · 이름 · 있는 곳 · 상태 이름표 · 값. 눌러서 고른다 (12-26에 줄임).</summary>
    public class RecoveryCandidateRow : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Button button;
        public Image frame, inner;
        public UIFrameAnimator anim;
        public Text nameText;
        [Tooltip("있는 곳: 부대 1 · 전열")]
        public Text placeText;
        public Image tagBack;
        public Text tagText;
        [Tooltip("군자금 값 (모자라면 빨강)")]
        public Text costText;

        public Color normalColor = new Color(0.34f, 0.36f, 0.44f), selectedColor = new Color(1f, 0.85f, 0.45f);
        public Color innerColor = new Color(0.13f, 0.14f, 0.18f), innerSelectedColor = new Color(0.2f, 0.23f, 0.33f);
        public Color affordColor = new Color(1f, 0.85f, 0.45f), tooExpensiveColor = new Color(1f, 0.5f, 0.45f);
        [Tooltip("이름표 색: 쓰러짐 · 상처")]
        public Color fallenColor = new Color(0.66f, 0.2f, 0.18f), woundColor = new Color(0.59f, 0.38f, 0.13f);

        public void Bind(SquadMember member, string place, int cost, bool enoughGold, bool selected)
        {
            bool has = member != null && member.data != null;
            gameObject.SetActive(has);
            if (!has) return;
            frame.color = selected ? selectedColor : normalColor;
            inner.color = selected ? innerSelectedColor : innerColor;
            anim.SetFrames(member.data.idleFrames, member.data.frameRate);
            anim.SetPlaying(false);
            nameText.text = (member.IsLeader ? "★" : "") + member.data.unitName;
            placeText.text = place;
            bool fallen = CampaignProgress.CareFor(member) == RecoveryKind.Revive;
            tagBack.color = fallen ? fallenColor : woundColor;
            tagText.text = fallen ? "쓰러짐" : $"상처 {member.wounds}";
            costText.text = cost.ToString();
            costText.color = enoughGold ? affordColor : tooExpensiveColor;
        }
    }
}
